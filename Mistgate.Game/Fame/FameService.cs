using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Progress;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Fame;

/// <summary>
/// Reputation (fame). Each FAME_QUEST scores the character's PLAYDATA counter (PlayDataId) times its RewardScore, plus
/// the reputation points awarded straight to that quest (a defeated bounty target's points: WantedBountyService). The
/// quests are grouped by FAME_CATEGORY; the character's reputation is the sum of every quest's score.
/// </summary>
public sealed class FameService(GameDbContext db, GameTables data, ProgressService progress)
{
    /// <summary>The fame level shown until fame levels are earned.</summary>
    public const uint StartLevel = 1;

    private DbSet<CharacterFameScore> Awarded => db.Set<CharacterFameScore>();

    /// <summary>Every FAME_CATEGORY with the scores of its quests.</summary>
    public async Task<List<fame_info>> CategoriesAsync(long characterId)
    {
        var playData = await progress.PlayDataAsync(characterId);
        var counts = playData.ToDictionary(entry => entry.PlayDataId, entry => entry.Count);

        var awarded = await Awarded
            .AsNoTracking()
            .Where(score => score.CharacterId == characterId)
            .ToDictionaryAsync(score => score.FameQuestId, score => score.Score);

        return data.Table("FAME_CATEGORY").Rows
            .Select(category => Category(category.Int("CategoryId"), counts, awarded))
            .ToList();
    }

    /// <summary>The character's reputation: the scores of all its fame quests.</summary>
    public static ulong Total(IEnumerable<fame_info> categories) =>
        categories
            .SelectMany(category => category.FameQuestList)
            .Aggregate(0UL, (total, quest) => total + quest.FameScore);

    /// <summary>
    /// Award <paramref name="points"/> reputation to the fame quest <paramref name="fameQuestId"/> of the player and push
    /// GAME_CLIENT_FAME_DATA (add_score and the quest's category). Returns the points awarded (0 for an unknown quest).
    /// </summary>
    public async Task<long> AwardAsync(PlayerEntity player, int fameQuestId, long points)
    {
        var quest = data.Table("FAME_QUEST").Find("FameQuestId", fameQuestId);
        if (quest is null || points <= 0)
        {
            return 0;
        }

        await AddScoreAsync(player.CharacterId, fameQuestId, points);

        var categoryId = CategoryOf(quest);
        var categories = await CategoriesAsync(player.CharacterId);
        var update = new GAME_CLIENT_FAME_DATA
        {
            AddScore = (ulong)points,
            FameData = categories.FirstOrDefault(category => category.FameCategoryId == categoryId)
                       ?? Category(categoryId, [], []),
            Level = StartLevel,
        };
        await player.SendToAsync(PacketType.GameClientFameData, update);

        return points;
    }

    /// <summary>
    /// Add to the stored score in one statement, so awards landing at the same time all count; the first award inserts
    /// the row, and an award that loses the race to insert it adds to the row the other one made.
    /// </summary>
    private async Task AddScoreAsync(long characterId, int fameQuestId, long points)
    {
        if (await IncrementAsync(characterId, fameQuestId, points))
        {
            return;
        }

        var score = new CharacterFameScore { CharacterId = characterId, FameQuestId = fameQuestId, Score = points };
        Awarded.Add(score);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            db.Entry(score).State = EntityState.Detached;

            if (!await IncrementAsync(characterId, fameQuestId, points))
            {
                throw;
            }
        }
    }

    private async Task<bool> IncrementAsync(long characterId, int fameQuestId, long points)
    {
        var now = DateTime.UtcNow;
        var updated = await Awarded
            .Where(entry => entry.CharacterId == characterId && entry.FameQuestId == fameQuestId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(entry => entry.Score, entry => entry.Score + points)
                .SetProperty(entry => entry.UpdatedAt, now));

        return updated > 0;
    }

    private fame_info Category(int categoryId, Dictionary<int, long> counts, Dictionary<int, long> awarded)
    {
        var info = new fame_info { FameCategoryId = categoryId };

        foreach (var quest in data.Table("FAME_QUEST").Where("CatrgoryId", categoryId))
        {
            var questId = quest.Int("FameQuestId");
            var earned = counts.GetValueOrDefault(quest.Int("PlayDataId")) * quest.Long("RewardScore");
            var score = Math.Max(0, earned + awarded.GetValueOrDefault(questId));

            info.FameQuestList.Add(new fame_quest { FameQuestId = questId, FameScore = (ulong)score });
        }

        return info;
    }

    // The column name is misspelled in the table.
    private static int CategoryOf(CsvRow quest) => quest.Int("CatrgoryId");
}
