using Mistgate.Domain.Items;
using Mistgate.Game.Achievements;
using Mistgate.GameData;

namespace Mistgate.Game.Items.Enhancement;

/// <summary>
/// Item enhancement (smelting); used by single and multi smelting. Every attempt counts on the enhancement play-data
/// counters (attempts, successes and the level reached, failures and the level aimed at).
/// </summary>
public sealed class SmeltingService(ItemOpsService itemOps, PlayDataService playData)
{
    private const int MaterialSlots = 4;
    private const int IncreaseSlots = 4;

    /// <summary>Smelting row for enhancing an item of this definition to <paramref name="targetLevel"/>.</summary>
    public CsvRow? Row(CsvRow definition, int targetLevel)
    {
        var grade = definition.Int("Grade");
        var mainType = definition.Int("MainType");
        var subType = definition.Int("SubType");
        var rows = itemOps.Table("ITEM_SMELTING").Rows;

        bool Matches(CsvRow row, int rowSubType) =>
            row.Int("Grade") == grade
            && row.Int("MainType") == mainType
            && row.Int("SubType") == rowSubType
            && row.Int("SmetingCount") == targetLevel;

        // A row for the exact sub type wins over the generic one (sub type 0).
        return rows.FirstOrDefault(row => Matches(row, subType)) ?? rows.FirstOrDefault(row => Matches(row, 0));
    }

    /// <summary>
    /// One smelting attempt. Materials are the client-chosen stacks; when none are given the table's material is charged.
    /// </summary>
    public async Task<SmeltResult> SmeltAsync(long characterId, ulong itemUid, IList<(ulong Uid, int Count)> materials, ItemChanges changes)
    {
        var item = await itemOps.FindAsync(characterId, itemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        if (item is null || definition is null)
        {
            return new(ItemOpsService.ErrNotFound, SmeltOutcome.Fail, null, false);
        }

        var maxLevel = definition.Int("SmeltingMaxCount");
        if (maxLevel > 0 && item.SmeltingLevel >= maxLevel)
        {
            return new(ItemOpsService.ErrMax, SmeltOutcome.Fail, item, false);
        }

        var row = Row(definition, item.SmeltingLevel + 1);
        if (row is null)
        {
            return new(ItemOpsService.ErrMax, SmeltOutcome.Fail, item, false);
        }

        var costs = ItemOpsService.Cost(row, "MaterialCostValueType01", "MaterialCostValue01");
        costs.AddRange(ItemOpsService.Cost(row, "MaterialCostValueType02", "MaterialCostValue02"));

        var chosen = materials.Where(material => material.Uid != itemUid).ToList();
        var byTable = chosen.Count == 0
            ? ItemOpsService.Pairs(row, "MaterialItemUseId{0:00}", "MaterialItemCount{0:00}", MaterialSlots).Take(1).ToList()
            : [];

        var charged = await itemOps.ChargeAsync(characterId, changes, byTable, costs, chosen, exclude: [item.Id]);
        if (charged != ItemOpsService.Ok)
        {
            return new(charged, SmeltOutcome.Fail, item, false);
        }

        var levelBefore = item.SmeltingLevel;
        if (ItemOpsService.Roll(row.Int("SmetingSuccessProbability")))
        {
            var increase = RollIncrease(row);
            var raised = item.SmeltingLevel + increase;
            item.SmeltingLevel = maxLevel > 0 ? Math.Min(maxLevel, raised) : raised;

            await CountAsync(characterId, item.ItemIndex, definition, levelBefore, item.SmeltingLevel, succeeded: true);

            return new(ItemOpsService.Ok, SmeltOutcome.Success, item, false);
        }

        await CountAsync(characterId, item.ItemIndex, definition, levelBefore, levelBefore, succeeded: false);

        return Fail(row, item);
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    /// <summary>The attempt on the enhancement play-data counters (tracked: the caller saves).</summary>
    private Task CountAsync(long characterId, int itemIndex, CsvRow definition, int levelBefore, int levelAfter, bool succeeded)
    {
        var mainType = definition.Int("MainType");
        var maxLevel = definition.Int("SmeltingMaxCount");
        var events = PlayDataEvents.Enhanced(itemIndex, mainType, levelBefore, levelAfter, maxLevel, succeeded);

        return playData.TrackAsync(null, characterId, events);
    }

    /// <summary>How many levels a success adds: one of the row's weighted steps, or 1 when it has none.</summary>
    private static int RollIncrease(CsvRow row)
    {
        var steps = Enumerable.Range(1, IncreaseSlots)
            .Select(slot => (Count: row.Int($"IncreaseCount{slot:00}"), Rate: row.Int($"IncreaseProbability{slot:00}")))
            .Where(step => step.Count > 0)
            .ToList();

        if (steps.Count == 0)
        {
            return 1;
        }

        return steps[Math.Max(0, ItemOpsService.Pick(steps, step => step.Rate))].Count;
    }

    /// <summary>A failed attempt keeps, lowers or breaks the item; equipped items never break (they are kept instead).</summary>
    private SmeltResult Fail(CsvRow row, InventoryItem item)
    {
        var outcomes = new List<(SmeltOutcome Kind, int Rate)>
        {
            (SmeltOutcome.Keep, row.Int("KeepProbability")),
            (SmeltOutcome.Down, row.Int("DownProbability")),
            (SmeltOutcome.Break, row.Int("BreakProbability")),
        };

        var outcome = outcomes.Sum(candidate => candidate.Rate) <= 0
            ? SmeltOutcome.Keep
            : outcomes[Math.Max(0, ItemOpsService.Pick(outcomes, candidate => candidate.Rate))].Kind;

        if (outcome == SmeltOutcome.Down)
        {
            var decrease = Math.Max(1, row.Int("DecreaseCount01"));
            item.SmeltingLevel = Math.Max(0, item.SmeltingLevel - decrease);
        }

        if (outcome == SmeltOutcome.Break && !item.IsEquipped)
        {
            itemOps.Inv.Delete(item);

            return new(ItemOpsService.Ok, outcome, null, true);
        }

        var reported = outcome == SmeltOutcome.Break ? SmeltOutcome.Keep : outcome;

        return new(ItemOpsService.Ok, reported, item, false);
    }
}
