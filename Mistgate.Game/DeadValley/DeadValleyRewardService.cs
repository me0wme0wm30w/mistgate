using Mistgate.Game.Achievements;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// End-of-battle Dead Valley rewards (DEAD_VALLEY_REWARD rows of DEAD_VALLEY_INFO.Reward_GroupId): RankType 0 rows pay
/// the team ranks RankNumber..RankEnd, the RankType 1 row is the MVP bonus. Each row pays its Ranking_Reward01-05 and
/// MVP_Reward01-05 (id, _Value count) pairs. A battle scoring under Reward_MinScore earns nothing.
/// </summary>
public sealed class DeadValleyRewardService(
    DeadValleyRulesRegistry rules,
    GameTables data,
    RewardService rewards,
    PlayDataService playData)
{
    private const int TeamRankType = 0, MvpRankType = 1;
    private const int RewardSlots = 5;

    private static readonly string[] RewardColumns = ["Ranking_Reward", "MVP_Reward"];

    /// <summary>
    /// Grant the outcome's rewards; returns the bag and the team-rank / MVP items given. The finished battle (and an MVP)
    /// counts on the Valley of Life and Death play-data counters whatever its score.
    /// </summary>
    public async Task<(RewardBag Bag, List<_simple_item_info> RankItems, List<_simple_item_info> MvpItems)> GrantAsync(
        DeadValleyOutcome outcome)
    {
        await playData.RecordAsync(null, outcome.CharacterId, PlayDataEvents.DeadValleyFinished(outcome.IsMvp));

        var bag = new RewardBag();
        if (outcome.Score < rules.RewardMinScore)
        {
            return (bag, [], []);
        }

        var rankItems = Items(TeamRankType, outcome.TeamRank);
        var mvpItems = outcome.IsMvp ? Items(MvpRankType, 1) : [];

        foreach (var item in rankItems.Concat(mvpItems))
        {
            await rewards.GrantAsync(outcome.CharacterId, item.Itemindex, item.Itemcount, bag);
        }

        await rewards.SaveAsync();

        return (bag, rankItems, mvpItems);
    }

    /// <summary>Reward pairs of the rows of <paramref name="rankType"/> covering <paramref name="rank"/>.</summary>
    public List<_simple_item_info> Items(int rankType, int rank)
    {
        return data.Table("DEAD_VALLEY_REWARD")
            .Where("GroupId", rules.RewardGroupId)
            .Where(row => row.Int("RankType") == rankType && row.Int("RankNumber") <= rank && rank <= row.Int("RankEnd"))
            .SelectMany(RowItems)
            .ToList();
    }

    private static IEnumerable<_simple_item_info> RowItems(CsvRow row)
    {
        return RewardColumns
            .SelectMany(prefix => Enumerable.Range(1, RewardSlots).Select(slot => $"{prefix}{slot:00}"))
            .Select(column => new _simple_item_info { Itemindex = row.Int(column), Itemcount = row.Int(column + "_Value") })
            .Where(item => item.Itemindex > 0 && item.Itemcount > 0);
    }
}
