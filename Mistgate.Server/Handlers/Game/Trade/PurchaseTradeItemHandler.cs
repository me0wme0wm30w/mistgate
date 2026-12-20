using Mistgate.Game.Items;
using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Trade;

/// <summary>
/// CLIENT_GAME_PURCHASE_TRADE_ITEM -> pays and receives the item (GAME_CLIENT_PUCHASE_TRADE_ITEM_DATA) +
/// GAME_CLIENT_PURCHASE_TRADE_ITEM {balance}; the seller gets GAME_CLIENT_PURCHASE_NOTIFY.
/// </summary>
[Packet(PacketType.ClientGamePurchaseTradeItem)]
public sealed class PurchaseTradeItemHandler(TradeService trade) : PacketHandler<CLIENT_GAME_PURCHASE_TRADE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PURCHASE_TRADE_ITEM req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var (result, balance, item, _) = await trade.PurchaseAsync(me, (long)req.TradeUid);

        if (item is not null)
        {
            var itemData = new GAME_CLIENT_PUCHASE_TRADE_ITEM_DATA();
            itemData.PurchaseItem.Add(InventoryService.View(item));
            await ctx.SendAsync(PacketType.GameClientPuchaseTradeItemData, itemData);
        }

        var reply = new GAME_CLIENT_PURCHASE_TRADE_ITEM { Result = result };
        if (balance is not null)
        {
            reply.PurchaseCostInfo.Add(balance);
        }

        await ctx.SendAsync(PacketType.GameClientPurchaseTradeItem, reply);
    }
}
