using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Ranking;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Ranking;

/// <summary>
/// Rankings computed live from the character and clan tables, per world: power (combat point) and level, overall and per
/// class, and clan power. Ranking rewards depend on the ranking category and rank range, claimable once per UTC day.
/// </summary>
public sealed class RankingService(GameDbContext db, GameTables data, RewardService rewards)
{
    private const int DailyRewardSlots = 4;

    private IQueryable<Character> Live => db.Characters.AsNoTracking().Where(character => character.DeletedAt == null);

    public Task<int> PowerRankAsync(long characterId) => CharacterRankAsync(characterId, new(RankingMetric.Power, 0));

    public Task<int> LevelRankAsync(long characterId) => CharacterRankAsync(characterId, new(RankingMetric.Level, 0));

    /// <summary>
    /// Rank of the character in a RANKING_CATEGORY: in its world (and class for a class category), or its clan's rank for
    /// clan power. 0 = not ranked (another class's category, no clan, or a score this server does not keep).
    /// </summary>
    public async Task<int> RankAsync(long characterId, int categoryId)
    {
        var category = RankingCategory.From(categoryId);

        return category.Metric switch
        {
            RankingMetric.ClanPower => await ClanRankAsync(characterId),
            RankingMetric.None => 0,
            _ => await CharacterRankAsync(characterId, category),
        };
    }

    /// <summary>Top characters of a power or level category in one world (rankings are per world; 0 = all worlds).</summary>
    public async Task<List<RankingEntry>> TopAsync(int count, int worldId, RankingCategory category)
    {
        var rivals = Live.Where(character => (worldId == 0 || character.WorldId == worldId)
            && (category.ClassId == 0 || character.ClassId == category.ClassId));
        var byLevel = category.Metric == RankingMetric.Level;

        var ordered = byLevel
            ? rivals.OrderByDescending(character => character.Level).ThenByDescending(character => character.Exp)
            : rivals.OrderByDescending(character => character.CombatPoint);
        var top = await ordered.ThenBy(character => character.Id).Take(count).ToListAsync();

        return top
            .Select((character, index) => new RankingEntry(
                index + 1,
                character.Id,
                character.Name,
                character.ClassId,
                character.Level,
                byLevel ? character.Level : character.CombatPoint,
                character.WorldId))
            .ToList();
    }

    /// <summary>Top characters by power of one world (0 = all worlds).</summary>
    public Task<List<RankingEntry>> TopAsync(int count, int worldId = 0) =>
        TopAsync(count, worldId, new(RankingMetric.Power, 0));

    /// <summary>Clans of one world by clan power (the members' combat points added up), strongest first.</summary>
    public async Task<List<(Guild Guild, long Power)>> ClanPowersAsync(int worldId)
    {
        var clans = await db.Set<Guild>()
            .AsNoTracking()
            .Where(guild => worldId == 0 || guild.WorldId == worldId)
            .ToListAsync();

        var memberPowers = await db.Set<GuildMember>()
            .Join(Live, member => member.CharacterId, character => character.Id, (member, character) => new
            {
                member.GuildId,
                character.CombatPoint,
            })
            .ToListAsync();
        var powers = memberPowers
            .GroupBy(member => member.GuildId)
            .ToDictionary(group => group.Key, group => group.Sum(member => (long)member.CombatPoint));

        return clans
            .Select(guild => (Guild: guild, Power: powers.GetValueOrDefault(guild.Id)))
            .OrderByDescending(clan => clan.Power)
            .ThenBy(clan => clan.Guild.Id)
            .ToList();
    }

    private async Task<int> CharacterRankAsync(long characterId, RankingCategory category)
    {
        var me = await Live.FirstOrDefaultAsync(character => character.Id == characterId);
        if (me is null || (category.ClassId != 0 && me.ClassId != category.ClassId))
        {
            return 0;
        }

        var rivals = Live.Where(other => other.WorldId == me.WorldId
            && (category.ClassId == 0 || other.ClassId == category.ClassId));

        var ahead = category.Metric == RankingMetric.Level
            ? await rivals.CountAsync(other => other.Level > me.Level
                || (other.Level == me.Level && (other.Exp > me.Exp || (other.Exp == me.Exp && other.Id < me.Id))))
            : await rivals.CountAsync(other => other.CombatPoint > me.CombatPoint
                || (other.CombatPoint == me.CombatPoint && other.Id < me.Id));

        return 1 + ahead;
    }

    private async Task<int> ClanRankAsync(long characterId)
    {
        var membership = await db.Set<GuildMember>().AsNoTracking().FirstOrDefaultAsync(member => member.CharacterId == characterId);
        var clan = membership is null ? null : await db.Set<Guild>().FindAsync(membership.GuildId);
        if (clan is null)
        {
            return 0;
        }

        var ranked = await ClanPowersAsync(clan.WorldId);

        return 1 + ranked.FindIndex(entry => entry.Guild.Id == clan.Id);
    }

    public Task<int> LikesAsync(long characterId) =>
        db.Set<HallOfHeroVote>().CountAsync(vote => vote.TargetId == characterId);

    public Task<bool> VotedTodayAsync(long characterId)
    {
        var today = ProfileService.Today;

        return db.Set<HallOfHeroVote>().AnyAsync(vote => vote.VoterId == characterId && vote.Day == today);
    }

    public async Task<int> VoteAsync(long voterId, long targetId)
    {
        if (voterId == targetId || !await Live.AnyAsync(character => character.Id == targetId))
        {
            return (int)PacketError.RankingInvalidRank;
        }

        if (await VotedTodayAsync(voterId))
        {
            return (int)PacketError.RankingAlredyHallOfHeroLikeVote;
        }

        db.Set<HallOfHeroVote>().Add(new HallOfHeroVote { VoterId = voterId, TargetId = targetId, Day = ProfileService.Today });
        await db.SaveChangesAsync();

        return 0;
    }

    public async Task<RankingClaim> ClaimRewardAsync(long characterId, int rankingType)
    {
        var bag = new RewardBag();
        var rank = await RankAsync(characterId, rankingType);

        var reward = data.Table("RANKING_REWARD")
            .Where("CategoryId", rankingType)
            .FirstOrDefault(row => rank >= row.Int("RankNumber") && rank <= Math.Max(row.Int("RankNumber"), row.Int("RankEnd")));

        if (reward is null)
        {
            return new((int)PacketError.RankingInvalidRank, bag);
        }

        var today = ProfileService.Today;
        var claimedToday = await db.Set<RankingRewardClaim>().AnyAsync(claim =>
            claim.CharacterId == characterId && claim.RankingType == rankingType && claim.Day == today);

        if (claimedToday)
        {
            return new((int)PacketError.RankingAlreadyGetReward, bag);
        }

        for (var slot = 1; slot <= DailyRewardSlots; slot++)
        {
            var type = reward.Int($"DailyRewardType{slot}");
            var id = reward.Long($"DailyRewardId{slot}");
            var value = reward.Long($"DailyRewardValue{slot}");

            if (id > 0 && value > 0)
            {
                await rewards.GrantAsync(characterId, id, value, bag, type);
            }
        }

        db.Set<RankingRewardClaim>().Add(new RankingRewardClaim
        {
            CharacterId = characterId,
            RankingType = rankingType,
            Day = today,
        });
        await db.SaveChangesAsync();

        return new(0, bag);
    }
}
