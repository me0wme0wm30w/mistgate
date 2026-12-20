using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_SELL_INVEN_ITEM {sell_items[uid, count]} -> sell at ITEM.SellPrice for copper
/// -> GAME_CLIENT_SELL_INVEN_ITEM.
/// </summary>
[Packet(PacketType.ClientGameSellInvenItem)]
public sealed class SellInvenItemHandler(ItemOpsService itemOps, CharacterStatsService stats)
    : PacketHandler<_packet_c_sellInvenItem>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_sellInvenItem req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new _packet_s_sellInvenItem();
        var items = await itemOps.Inv.FindManyAsync(characterId, req.SellItems.Select(sold => (long)sold.Itemuid));

        long total = 0;
        var toSell = new List<(ulong, int)>();
        foreach (var sold in req.SellItems)
        {
            var item = items.FirstOrDefault(candidate => candidate.Id == (long)sold.Itemuid);
            var definition = item is null ? null : itemOps.Def(item.ItemIndex);
            if (item is null || definition is null || item.IsEquipped || item.IsLocked)
            {
                continue;
            }

            int requested = sold.Itemcount <= 0 ? item.StackCount : sold.Itemcount;
            int sellCount = Math.Clamp(requested, 1, item.StackCount);
            toSell.Add((sold.Itemuid, sellCount));
            total += definition.Long("SellPrice") * sellCount;
        }

        var changes = new ItemChanges();
        if (toSell.Count > 0 && await itemOps.ChargeAsync(characterId, changes, uids: toSell) == ItemOpsService.Ok)
        {
            await itemOps.GiveCostAsync(characterId, ItemOpsService.CopperCostType, total, changes);
            await itemOps.SaveAsync();
        }

        reply.UpdateItems.AddRange(changes.Stacks);

        var copper = await itemOps.Inv.CurrencyAsync(characterId, ItemOpsService.CopperCostType);
        reply.CostInfo = new _cost_info { CostSubType = ItemOpsService.CopperCostType, CurrentValue = copper.Amount };
        reply.Sellinfo = new _cost_info
        {
            CostSubType = ItemOpsService.CopperCostType,
            CurrentValue = changes.Stacks.Count > 0 ? total : 0,
        };

        await ctx.SendAsync(PacketType.GameClientSellInvenItem, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
