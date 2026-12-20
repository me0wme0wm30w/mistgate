using Mistgate.Domain.Characters;
using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Dragon gear blessing slots (DRAGONGEAR_BLESS_DEFINE rows, <see cref="GrowthKind.DragonBless"/> keyed by RowId): feeding
/// items gives DRAGONGEAR_BLESS_GROW.DragonGearExp each (GrowCostCount of the slot's GrowCostType); levels need
/// DRAGONGEAR_BLESS_OPTION.Exp (Class, BlessId, Level) up to Max_Level.
/// </summary>
public sealed class DragonBlessService(ItemOpsService itemOps, GrowthService growth)
{
    public async Task<List<_dragon_gear_bless_info>> ListAsync(long characterId)
    {
        var slotGrowth = (await growth.ListAsync(characterId, GrowthKind.DragonBless)).ToDictionary(slot => slot.Key);

        return itemOps.Table("DRAGONGEAR_BLESS_DEFINE").Rows
            .Select(definition =>
            {
                var slot = slotGrowth.GetValueOrDefault(definition.Int("RowId"));
                return new _dragon_gear_bless_info
                {
                    SlotId = definition.Int("RowId"),
                    SlotNum = definition.Int("SlotNumber"),
                    SlotLevel = slot?.Level ?? 0,
                    SlotExp = (int)(slot?.Exp ?? 0),
                };
            })
            .ToList();
    }

    public async Task<int> GrowAsync(
        long characterId,
        int slotId,
        IList<_dragon_bless_upgrade_item> feed,
        ItemChanges changes)
    {
        var definition = itemOps.Table("DRAGONGEAR_BLESS_DEFINE").Find("RowId", slotId);
        var character = await itemOps.CharacterAsync(characterId);
        if (definition is null || character is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var slot = await growth.GetAsync(characterId, GrowthKind.DragonBless, slotId);
        slot.Grade = definition.Int("SlotNumber");

        var maxLevel = definition.Int("Max_Level");
        if (maxLevel > 0 && slot.Level >= maxLevel)
        {
            return ItemOpsService.ErrMax;
        }

        var (feedResult, gainedExp, cost) = await AppraiseFeedAsync(characterId, feed);
        if (feedResult != ItemOpsService.Ok)
        {
            return feedResult;
        }

        var chargeResult = await itemOps.ChargeAsync(
            characterId,
            changes,
            costs: [(definition.Int("GrowCostType"), cost)],
            uids: feed.Select(entry => (entry.ItemUid, Math.Max(1, entry.Count))));
        if (chargeResult != ItemOpsService.Ok)
        {
            return chargeResult;
        }

        slot.Exp += gainedExp;
        LevelUp(slot, LevelOptions(slotId, character), maxLevel);

        return ItemOpsService.Ok;
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    /// <summary>Exp and cost of the fed items; ErrMaterial when one is missing or not a valid blessing material.</summary>
    private async Task<(int Result, long Exp, long Cost)> AppraiseFeedAsync(long characterId, IList<_dragon_bless_upgrade_item> feed)
    {
        var items = await itemOps.Inv.FindManyAsync(characterId, feed.Select(entry => (long)entry.ItemUid));
        var growRows = itemOps.Table("DRAGONGEAR_BLESS_GROW").Rows;
        long exp = 0;
        long cost = 0;

        foreach (var entry in feed)
        {
            var item = items.FirstOrDefault(candidate => candidate.Id == (long)entry.ItemUid);
            var growRow = item is null
                ? null
                : growRows.FirstOrDefault(row =>
                    itemOps.Matches(item, row.Int("ItemUseId"))
                    && row.Int("SmeltingGrade") <= item.SmeltingLevel);
            if (growRow is null)
            {
                return (ItemOpsService.ErrMaterial, 0, 0);
            }

            var count = Math.Max(1, entry.Count);
            exp += growRow.Long("DragonGearExp") * count;
            cost += growRow.Long("GrowCostCount") * count;
        }

        return (ItemOpsService.Ok, exp, cost);
    }

    private List<CsvRow> LevelOptions(int slotId, Character character)
    {
        return itemOps.Table("DRAGONGEAR_BLESS_OPTION").Rows
            .Where(row => row.Int("BlessId") == slotId)
            .Where(row => row.Int("Class") == character.ClassId || row.Int("Class") == 0)
            .ToList();
    }

    private static void LevelUp(CharacterGrowth slot, List<CsvRow> options, int maxLevel)
    {
        while (maxLevel == 0 || slot.Level < maxLevel)
        {
            var needed = options.FirstOrDefault(row => row.Int("Level") == slot.Level)?.Long("Exp") ?? 0;
            if (needed <= 0 || slot.Exp < needed)
            {
                break;
            }

            slot.Exp -= needed;
            slot.Level++;
        }
    }
}
