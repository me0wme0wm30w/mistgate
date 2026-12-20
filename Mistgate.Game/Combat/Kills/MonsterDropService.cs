using Mistgate.Config;
using Mistgate.Game.Costs;
using Mistgate.Game.Rolls;
using Mistgate.GameData;

namespace Mistgate.Game.Combat.Kills;

/// <summary>
/// Rolls a monster's loot from DROP_ITEM (MONSTER.DropItemId):
///  - up to three currency rewards, each with its own chance (per 100000) and amount range;
///  - reward slots A..F: each slot has a chance (per 100000) and a pick count; every pick chooses one of the slot's item
///    groups by weight, then one random item of that DROP_ITEMGROUP (class 0 or the killer's class) with its count range.
/// Monsters without a drop table give a little copper so kills always feel rewarded.
/// The operator rates scale the slot chances (ServerConfig.DropRatePercent) and the currency amounts
/// (ServerConfig.MoneyDropRatePercent); 100 = the table values.
/// </summary>
public sealed class MonsterDropService(GameTables data, ServerConfig config)
{
    private const long PercentScale = 100;

    private const double RateBase = 100_000;
    private const int CurrencySlots = 3;
    private const int GroupsPerSlot = 3;
    private const int MaxPicksPerSlot = 10;
    private const int MaxItemsPerGroupRow = 99;
    private const double FallbackCopperChance = 0.6;

    private static readonly string[] Slots = ["A", "B", "C", "D", "E", "F"];

    public (List<(int CostType, long Amount)> Costs, List<(int ItemId, int Count)> Items) Roll(
        int dropItemId,
        int classId,
        int monsterLevel)
    {
        var costs = new List<(int, long)>();
        var items = new List<(int, int)>();

        var row = dropItemId > 0 ? data.Table("DROP_ITEM").Find("DropItemId", dropItemId) : null;
        if (row is null)
        {
            if (Random.Shared.NextDouble() < FallbackCopperChance)
            {
                costs.Add((MoneyId.Copper, ScaleMoney(5L + monsterLevel * Random.Shared.Next(2, 6))));
            }

            return (costs, items);
        }

        costs.AddRange(RollCurrencies(row));

        foreach (var slot in Slots)
        {
            items.AddRange(RollSlot(row, slot, classId));
        }

        return (costs, items);
    }

    private IEnumerable<(int, long)> RollCurrencies(CsvRow row)
    {
        for (var i = 1; i <= CurrencySlots; i++)
        {
            var costType = row.Int($"RewardCostType{i:00}");
            if (costType <= 0 || !Chance(row.Int($"RewardCostRate{i:00}")))
            {
                continue;
            }

            var min = row.Long($"RewardCostCountMin{i:00}");
            var max = Math.Max(min, row.Long($"RewardCostCountMax{i:00}"));

            if (max > 0)
            {
                var amount = ScaleMoney(Random.Shared.NextInt64(min, max + 1));
                if (amount > 0)
                {
                    yield return (costType, amount);
                }
            }
        }
    }

    private List<(int, int)> RollSlot(CsvRow row, string slot, int classId)
    {
        var items = new List<(int, int)>();
        var dropRate = (long)row.Int($"{slot}RewardDropRate") * Math.Max(0, config.DropRatePercent) / PercentScale;
        if (!Chance((int)Math.Min(int.MaxValue, dropRate)))
        {
            return items;
        }

        var minPicks = Math.Max(1, row.Int($"{slot}RewardLoopCountMin"));
        var maxPicks = Math.Max(minPicks, row.Int($"{slot}RewardLoopCountMax"));
        var picks = Random.Shared.Next(minPicks, maxPicks + 1);

        var groups = Enumerable.Range(1, GroupsPerSlot)
            .Select(n => (Id: row.Int($"{slot}RewardItem{n:00}GroupId"), Rate: row.Int($"{slot}RewardItem{n:00}GroupRate")))
            .Where(group => group.Id > 0 && group.Rate > 0)
            .ToList();

        if (groups.Count == 0)
        {
            return items;
        }

        for (var pick = 0; pick < Math.Min(picks, MaxPicksPerSlot); pick++)
        {
            if (PickFromGroup(Weighted(groups), classId) is { } item)
            {
                items.Add(item);
            }
        }

        return items;
    }

    private (int, int)? PickFromGroup(int groupId, int classId)
    {
        var groupRows = data.Table("DROP_ITEMGROUP")
            .Where("DropItemGroupId", groupId)
            .Where(row => row.Int("ClassId") == 0 || row.Int("ClassId") == classId)
            .ToList();

        if (groupRows.Count == 0)
        {
            return null;
        }

        var groupRow = groupRows[Random.Shared.Next(groupRows.Count)];

        var entries = Enumerable.Range(1, MaxItemsPerGroupRow)
            .Select(n => n.ToString("00"))
            .TakeWhile(n => groupRow[$"ItemId{n}"] != "")
            .Select(n => (
                Item: groupRow.Int($"ItemId{n}"),
                Min: groupRow.Int($"Count{n}_Min"),
                Max: groupRow.Int($"Count{n}_Max")))
            .Where(entry => entry.Item > 0)
            .ToList();

        if (entries.Count == 0)
        {
            return null;
        }

        var chosen = entries[Random.Shared.Next(entries.Count)];
        var minCount = Math.Max(1, chosen.Min);
        var count = Random.Shared.Next(minCount, Math.Max(minCount, chosen.Max) + 1);

        return (chosen.Item, count);
    }

    /// <summary>A group id by GroupRate (the groups are non-empty and every rate is positive).</summary>
    private static int Weighted(List<(int Id, int Rate)> groups)
    {
        var index = WeightedRoll.Index(groups, group => group.Rate, ZeroWeightFallback.First);

        return groups[index].Id;
    }

    private long ScaleMoney(long amount) => amount * Math.Max(0, config.MoneyDropRatePercent) / PercentScale;

    private static bool Chance(int rate) => rate > 0 && Random.Shared.NextDouble() * RateBase < rate;
}
