using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Durability;

/// <summary>
/// CLIENT_GAME_ITEM_DURABILITY_REPAIR {item_uid}: restore ITEM.Durability, paying ITEM_DURABILITY_REPAIRCOST
/// (ItemMainType, ItemSubType, Grade, Tier) -> GAME_CLIENT_ITEM_DURABILITY_REPAIR.
/// </summary>
[Packet(PacketType.ClientGameItemDurabilityRepair)]
public sealed class ItemDurabilityRepairHandler(ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_ITEM_DURABILITY_REPAIR>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_DURABILITY_REPAIR req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var reply = new GAME_CLIENT_ITEM_DURABILITY_REPAIR();
        var item = await itemOps.FindAsync(characterId, req.ItemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        var changes = new ItemChanges();

        if (item is null || definition is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (definition.Int("Durability_RepairAble") == 0 && definition.Int("Durability") == 0)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else if (item.Durability >= definition.Int("Durability"))
        {
            reply.Result = ItemOpsService.ErrMax;
        }
        else
        {
            var repairCost = FindRepairCost(definition);
            var costs = repairCost is null ? [] : RepairCosts(repairCost);
            var materials = repairCost is null
                ? []
                : ItemOpsService.Pairs(repairCost, "ReqItemId{0:00}", "ReqItemCount{0:00}", 1);

            reply.Result = await itemOps.ChargeAsync(characterId, changes, materials, costs);
            if (reply.Result == ItemOpsService.Ok)
            {
                item.Durability = definition.Int("Durability");
                await itemOps.SaveAsync();
            }
        }

        reply.ItemDurability = new ITEM_DURABILITY { ItemUid = req.ItemUid, ItemDurability = item?.Durability ?? 0 };
        reply.RepairCostList.AddRange(changes.Costs);
        reply.RepairItemList.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientItemDurabilityRepair, reply);
    }

    private CsvRow? FindRepairCost(CsvRow definition) =>
        itemOps.Table("ITEM_DURABILITY_REPAIRCOST").Rows.FirstOrDefault(row =>
            row.Int("ItemMainType") == definition.Int("MainType")
            && row.Int("ItemSubType") == definition.Int("SubType")
            && row.Int("Grade") == definition.Int("Grade")
            && row.Int("Tier") == definition.Int("Tier"));

    private static List<(int Type, long Amount)> RepairCosts(CsvRow repairCost)
    {
        var first = ItemOpsService.Cost(repairCost, "ReqCostId01", "ReqCostCount01");
        var second = ItemOpsService.Cost(repairCost, "ReqCostId02", "ReqCostCount02");

        return first.Concat(second).ToList();
    }
}
