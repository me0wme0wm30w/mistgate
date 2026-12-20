using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Costs;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Achievements;

/// <summary>
/// Achievements (ACHIEVEMENT): progress is the character's PLAYDATA counter (PlayDataId) against CompleteCountAccrue;
/// claiming grants RewardGOLD + per-class reward items and records the claim. Repeatable achievements
/// (AchievementRepeat > 0) can be claimed again each time the counter passes another multiple of CompleteCount.
/// </summary>
public sealed class AchievementService(GameDbContext db, GameTables data, ProgressService progress, RewardService rewards)
{
    private static readonly string[] RewardItemColumns = ["01", "02"];

    private DbSet<CharacterAchievement> Achievements => db.Set<CharacterAchievement>();

    public CsvRow? Def(int achievementId) => data.Table("ACHIEVEMENT").Find("AchievementId", achievementId);

    public Task<List<CharacterAchievement>> ClaimedAsync(long characterId)
    {
        return Achievements.Where(a => a.CharacterId == characterId).ToListAsync();
    }

    /// <summary>Highest claimed grade per achievement group (GAME_CLIENT_CHARACTER_ACHIEVEMENT_CLEAR_DATA).</summary>
    public async Task<List<_character_achievement_complete_info>> CompletedAsync(long characterId)
    {
        var claimed = await ClaimedAsync(characterId);

        return claimed
            .GroupBy(a => a.GroupId)
            .Select(group => new _character_achievement_complete_info
            {
                AchievementGroupId = group.Key,
                AchievementGroupGrade = group.Max(a => a.Grade),
            })
            .ToList();
    }

    /// <summary>Claim one achievement. Tracked changes; caller saves.</summary>
    public async Task<AchievementClaim> ClaimAsync(long characterId, int classId, int achievementId, bool repeat)
    {
        var bag = new RewardBag();

        var definition = Def(achievementId);
        if (definition is null)
        {
            return new((int)PacketError.AchievementCompleteInfoNotMatch, bag);
        }

        var repeatable = definition.Int("AchievementRepeat") > 0;
        if (repeat && !repeatable)
        {
            return new((int)PacketError.AchievementCompleteInfoNotMatch, bag);
        }

        var claimed = await Achievements
            .FirstOrDefaultAsync(a => a.CharacterId == characterId && a.AchievementId == achievementId);

        var error = await ClaimErrorAsync(characterId, definition, claimed, repeatable);
        if (error != 0)
        {
            return new(error, bag);
        }

        await GrantRewardsAsync(characterId, classId, definition, bag);

        if (claimed is null)
        {
            Achievements.Add(new CharacterAchievement
            {
                CharacterId = characterId,
                AchievementId = achievementId,
                GroupId = definition.Int("AchievementGroupId"),
                Grade = definition.Int("AchievementGroupGrade"),
            });
        }
        else
        {
            claimed.RewardCount++;
            claimed.RewardedAt = DateTime.UtcNow;
        }

        return new(0, bag);
    }

    /// <summary>Achievement exp earned so far: ACHIEVEMENT.RewardAchievementExp of every claimed achievement (x claims for repeatable ones).</summary>
    public async Task<ulong> ExpAsync(long characterId)
    {
        var claimed = await ClaimedAsync(characterId);

        var total = claimed.Sum(achievement =>
        {
            var expPerClaim = Def(achievement.AchievementId)?.Long("RewardAchievementExp") ?? 0;
            return Math.Max(0L, expPerClaim * Math.Max(1, achievement.RewardCount));
        });

        return (ulong)total;
    }

    /// <summary>
    /// Whether the character has achieved <paramref name="achievementId"/>: claimed, or its PLAYDATA counter has reached
    /// the requirement (content conditions only need the achievement done, not its reward taken).
    /// </summary>
    public async Task<bool> IsAchievedAsync(long characterId, int achievementId)
    {
        if (Def(achievementId) is not { } definition)
        {
            return false;
        }

        var claimed = await Achievements.AnyAsync(a => a.CharacterId == characterId && a.AchievementId == achievementId);
        if (claimed)
        {
            return true;
        }

        var count = await progress.PlayDataCountAsync(characterId, definition.Int("PlayDataId"));

        return count >= Needed(definition);
    }

    public Task SaveAsync() => db.SaveChangesAsync();

    /// <summary>Counter value the first claim needs: CompleteCountAccrue, else CompleteCount (at least 1).</summary>
    private static long Needed(CsvRow definition)
    {
        var accrued = definition.Long("CompleteCountAccrue");

        return Math.Max(1, accrued > 0 ? accrued : definition.Long("CompleteCount"));
    }

    /// <summary>Checks the counter against the next claim's requirement and that the group's previous grade is claimed.</summary>
    private async Task<int> ClaimErrorAsync(long characterId, CsvRow definition, CharacterAchievement? claimed, bool repeatable)
    {
        var completeCount = definition.Long("CompleteCount");
        var needed = Needed(definition);
        var count = await progress.PlayDataCountAsync(characterId, definition.Int("PlayDataId"));

        if (claimed is not null && !repeatable)
        {
            return (int)PacketError.AchievementAlreadyReward;
        }

        var timesClaimed = claimed?.RewardCount ?? 0;
        var required = repeatable ? needed + timesClaimed * Math.Max(1, completeCount) : needed;
        if (count < required)
        {
            return (int)PacketError.AchievementNotClear;
        }

        var grade = definition.Int("AchievementGroupGrade");
        if (grade <= 1)
        {
            return 0;
        }

        var group = definition.Int("AchievementGroupId");
        var previousGradeClaimed = await Achievements
            .AnyAsync(a => a.CharacterId == characterId && a.GroupId == group && a.Grade >= grade - 1);

        return previousGradeClaimed ? 0 : (int)PacketError.AchievementNotClear;
    }

    private async Task GrantRewardsAsync(long characterId, int classId, CsvRow definition, RewardBag bag)
    {
        var gold = definition.Long("RewardGOLD");
        if (gold > 0)
        {
            await rewards.GrantAsync(characterId, MoneyId.Copper, gold, bag, RewardService.TypeMoney);
        }

        var goodsType = definition.Int("RewardGoodsType");
        var goodsCount = definition.Long("RewardGoodsCount");
        if (goodsType > 0 && goodsCount > 0)
        {
            await rewards.GrantAsync(characterId, goodsType, goodsCount, bag, RewardService.TypeMoney);
        }

        foreach (var column in RewardItemColumns)
        {
            var classItemIds = RewardService.Longs(definition, $"RewardItemId{column}");
            var itemCount = definition.Long($"RewardItemCount{column}");
            if (classItemIds.Length == 0 || itemCount <= 0)
            {
                continue;
            }

            var itemId = classItemIds[Math.Clamp(classId - 1, 0, classItemIds.Length - 1)];
            await rewards.GrantAsync(characterId, itemId, itemCount, bag, RewardService.TypeItem);
        }
    }
}
