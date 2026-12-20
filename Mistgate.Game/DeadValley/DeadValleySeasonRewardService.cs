using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Game.Mail;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Persistence;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// Season ranking rewards of the Dead Valley. Characters rank by season score (equal scores share a rank, a season
/// without points ranks nobody); the RANKING_SEASON_REWARD rows of the schedule's SeasonRewardGroupId (RankType 0,
/// RankNumber..RankEnd, the first matching row) pay their SeasonRewardId1-8 x SeasonRewardValue1-8 by system mail
/// (MailPresetId). Each paid character gets a record (ContentKinds.DeadValleySeasonReward, key = season) saved together
/// with its mail, so a season is never paid twice to anyone.
/// </summary>
public sealed class DeadValleySeasonRewardService(
    GameDbContext db,
    GameTables data,
    MailService mail,
    DeadValleySeasonRegistry seasons)
{
    private const int AbsoluteRank = 0;
    private const int RewardSlots = 8;

    private DbSet<ContentProgress> Progress => db.Set<ContentProgress>();

    /// <summary>Seasons before <paramref name="currentSeason"/> with a scoring character not paid yet.</summary>
    public Task<List<long>> UnpaidSeasonsAsync(int currentSeason)
    {
        var paid = Progress.Where(record => record.Kind == ContentKinds.DeadValleySeasonReward);

        return Progress
            .AsNoTracking()
            .Where(row => row.Kind == ContentKinds.DeadValley && row.Key < currentSeason && row.Value > 0)
            .Where(row => !paid.Any(record => record.CharacterId == row.CharacterId && record.Key == row.Key))
            .Select(row => row.Key)
            .Distinct()
            .ToListAsync();
    }

    /// <summary>Mail the season's ranking rewards to every scoring character not paid yet; returns how many got a mail.</summary>
    public async Task<int> PayAsync(long seasonId)
    {
        var standings = await Progress
            .AsNoTracking()
            .Where(row => row.Kind == ContentKinds.DeadValley && row.Key == seasonId && row.Value > 0)
            .Select(row => new { row.CharacterId, row.Value })
            .ToListAsync();

        var paid = (await Progress
            .AsNoTracking()
            .Where(record => record.Kind == ContentKinds.DeadValleySeasonReward && record.Key == seasonId)
            .Select(record => record.CharacterId)
            .ToListAsync())
            .ToHashSet();

        var owed = Rank(standings.Select(row => (row.CharacterId, row.Value)))
            .Where(standing => !paid.Contains(standing.CharacterId));

        var mailed = 0;
        foreach (var (characterId, score, rank) in owed)
        {
            Progress.Add(new ContentProgress
            {
                CharacterId = characterId,
                Kind = ContentKinds.DeadValleySeasonReward,
                Key = seasonId,
                Value = rank,
                Value2 = score,
                Time = UnixTime.Now,
            });

            if (RewardRow(rank) is not { } row)
            {
                await db.SaveChangesAsync();
                continue;
            }

            var (items, costs) = Goods(row);
            await mail.SendPresetAsync(characterId, row.Int("MailPresetId"), items, costs);
            mailed++;
        }

        return mailed;
    }

    /// <summary>Season standings: best score first, equal scores sharing a rank.</summary>
    public static List<(long CharacterId, long Score, int Rank)> Rank(IEnumerable<(long CharacterId, long Score)> standings)
    {
        var ordered = standings.OrderByDescending(standing => standing.Score).ThenBy(standing => standing.CharacterId).ToList();
        var ranked = new List<(long CharacterId, long Score, int Rank)>(ordered.Count);

        for (var i = 0; i < ordered.Count; i++)
        {
            var rank = i > 0 && ordered[i].Score == ordered[i - 1].Score ? ranked[i - 1].Rank : i + 1;
            ranked.Add((ordered[i].CharacterId, ordered[i].Score, rank));
        }

        return ranked;
    }

    /// <summary>The reward row of a season rank (null = the rank earns nothing).</summary>
    public CsvRow? RewardRow(int rank)
    {
        var group = seasons.Schedule?.Int("SeasonRewardGroupId") ?? 0;

        return data.Table("RANKING_SEASON_REWARD")
            .Where("SeasonRewardGroupId", group)
            .Where(row => row.Int("RankType") == AbsoluteRank && row.Int("RankNumber") <= rank && rank <= row.Int("RankEnd"))
            .OrderBy(row => row.Int("RankNumber"))
            .FirstOrDefault();
    }

    /// <summary>A reward row's attachments: items, and currencies for money ids.</summary>
    public static (List<(int ItemIndex, int Count)> Items, List<(int CostSubType, long Amount)> Costs) Goods(CsvRow row)
    {
        var rewards = Enumerable.Range(1, RewardSlots)
            .Select(slot => (Id: row.Int($"SeasonRewardId{slot}"), Count: row.Long($"SeasonRewardValue{slot}")))
            .Where(reward => reward.Id > 0 && reward.Count > 0)
            .ToList();

        var items = rewards.Where(reward => !RewardService.IsMoney(reward.Id)).Select(reward => (reward.Id, (int)reward.Count));
        var costs = rewards.Where(reward => RewardService.IsMoney(reward.Id)).Select(reward => (reward.Id, reward.Count));

        return (items.ToList(), costs.ToList());
    }
}
