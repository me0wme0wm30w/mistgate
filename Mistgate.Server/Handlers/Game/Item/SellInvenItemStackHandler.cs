using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_SELL_INVEN_ITEM_STACK {itemuid, sellcount}: sell part of a stack for copper. The client does not take the
/// _packet_s_sellInvenItem_stack reply, so the result is pushed as GAME_CLIENT_SELL_INVEN_ITEM (stack + balance).
/// </summary>
[Packet(PacketType.ClientGameSellInvenItemStack)]
public sealed class SellInvenItemStackHandler(ItemOpsService itemOps) : PacketHandler<_packet_c_sellInvenItem_stack>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_sellInvenItem_stack req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var item = await itemOps.FindAsync(characterId, req.Itemuid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        if (item is null || definition is null || item.IsEquipped || item.IsLocked)
        {
            return;
        }

        int requested = req.Sellcount <= 0 ? item.StackCount : req.Sellcount;
        int sellCount = Math.Clamp(requested, 1, item.StackCount);
        long total = definition.Long("SellPrice") * sellCount;

        var changes = new ItemChanges();
        if (await itemOps.ChargeAsync(characterId, changes, uids: [(req.Itemuid, sellCount)]) != ItemOpsService.Ok)
        {
            return;
        }

        await itemOps.GiveCostAsync(characterId, ItemOpsService.CopperCostType, total, changes);
        await itemOps.SaveAsync();

        var reply = new _packet_s_sellInvenItem
        {
            CostInfo = changes.Costs.FirstOrDefault() ?? new _cost_info { CostSubType = ItemOpsService.CopperCostType },
            Sellinfo = new _cost_info { CostSubType = ItemOpsService.CopperCostType, CurrentValue = total },
        };
        reply.UpdateItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientSellInvenItem, reply);
    }
}
