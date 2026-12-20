using Mistgate.Domain.Items;
using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_ITEM_DISMANTLE {meterial_items}: dismantle equipment. Each item is priced by ITEM_DISMANTLE_MATERIAL
/// (MainType, SubType, Grade, Tier, SmeltingCount -> points + cost); the points pick an ITEM_DISMANTLE row (by grade and
/// point range) whose drop items are rolled -> GAME_CLIENT_ITEM_DISMANTLE. Each dismantle counts on the disenchant
/// play-data counters (once, and once per item grade dismantled).
/// </summary>
[Packet(PacketType.ClientGameItemDismantle)]
public sealed class ItemDismantleHandler(ItemOpsService itemOps, CharacterStatsService stats, PlayDataService playData)
    : PacketHandler<CLIENT_GAME_ITEM_DISMANTLE>
{
    private const int DropSlots = 3;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_DISMANTLE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_ITEM_DISMANTLE();
        reply.MeterialItems.AddRange(req.MeterialItems);

        var items = await itemOps.Inv.FindManyAsync(characterId, req.MeterialItems.Select(material => (long)material.Itemuid));
        var costs = new List<(int, long)>();
        var points = new List<(int Grade, int Points)>();
        reply.Result = PriceItems(items, costs, points);

        var changes = new ItemChanges();
        if (items.Count == 0)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }

        if (reply.Result == 0)
        {
            var dismantled = items.Select(item => ((ulong)item.Id, item.StackCount));
            reply.Result = (uint)await itemOps.ChargeAsync(characterId, changes, costs: costs, uids: dismantled);

            if (reply.Result == 0)
            {
                await GiveDropsAsync(characterId, points, changes);
                await itemOps.SaveAsync();
                await playData.RecordAsync(ctx, characterId, PlayDataEvents.Disenchanted(points.Select(point => point.Grade)));
            }
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateMaterialItems.AddRange(changes.Stacks);
        reply.RewardIteminfo.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientItemDismantle, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }

    /// <summary>
    /// Collects each item's dismantle cost and points. Returns 0, or the error for the first item that cannot be
    /// dismantled (the remaining items are not priced).
    /// </summary>
    private uint PriceItems(IEnumerable<InventoryItem> items, List<(int, long)> costs, List<(int Grade, int Points)> points)
    {
        var materials = itemOps.Table("ITEM_DISMANTLE_MATERIAL").Rows;

        foreach (var item in items)
        {
            var definition = itemOps.Def(item.ItemIndex);
            if (definition is null || item.IsEquipped || item.IsLocked)
            {
                return (uint)ItemOpsService.ErrState;
            }

            var material = FindMaterial(materials, definition, item.SmeltingLevel);
            if (material is null)
            {
                return (uint)ItemOpsService.ErrNotFound;
            }

            costs.AddRange(ItemOpsService.Cost(material, "NeedCostType", "NeedCostCount"));
            points.Add((definition.Int("Grade"), material.Int("DismantlePoint")));
        }

        return 0;
    }

    /// <summary>
    /// The exact material row for the item, falling back to one that ignores sub type and smelting level.
    /// </summary>
    private static CsvRow? FindMaterial(IReadOnlyList<CsvRow> materials, CsvRow definition, int smeltingLevel)
    {
        var exact = materials.FirstOrDefault(row =>
            row.Int("MainType") == definition.Int("MainType")
            && row.Int("SubType") == definition.Int("SubType")
            && row.Int("Grade") == definition.Int("Grade")
            && row.Int("Tier") == definition.Int("Tier")
            && row.Int("SmeltingCount") == smeltingLevel);

        return exact ?? materials.FirstOrDefault(row =>
            row.Int("MainType") == definition.Int("MainType")
            && row.Int("Grade") == definition.Int("Grade")
            && row.Int("Tier") == definition.Int("Tier"));
    }

    /// <summary>Per grade, sums the points, picks the highest step they reach and rolls its drops.</summary>
    private async Task GiveDropsAsync(long characterId, List<(int Grade, int Points)> points, ItemChanges changes)
    {
        var dismantleRows = itemOps.Table("ITEM_DISMANTLE").Rows;

        foreach (var grade in points.GroupBy(entry => entry.Grade))
        {
            int totalPoints = grade.Sum(entry => entry.Points);
            var steps = dismantleRows
                .Where(row => row.Int("DismantleGrade") == grade.Key)
                .OrderBy(row => row.Int("DismantleStep"))
                .ToList();
            var step = steps.LastOrDefault(row => totalPoints >= row.Int("DismantlePointMin")) ?? steps.FirstOrDefault();
            if (step is null)
            {
                continue;
            }

            int dropCount = Math.Max(1, totalPoints / Math.Max(1, step.Int("DismantlePointMax")));
            for (int slot = 1; slot <= DropSlots; slot++)
            {
                if (ItemOpsService.Roll(step.Int($"DismantleDropRate{slot:00}")))
                {
                    await itemOps.GiveItemAsync(
                        characterId,
                        step.Int($"DismantleDropItemId{slot:00}"),
                        dropCount,
                        changes);
                }
            }
        }
    }
}
