using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Trade;

/// <summary>CLIENT_TRADE_PURCHASE_LOG_LIST -> TRADE_CLIENT_PURCHASE_LOG_LIST: what the caller bought.</summary>
[Packet(PacketType.ClientTradePurchaseLogList)]
public sealed class PurchaseLogListHandler(TradeService trade) : PacketHandler<CLIENT_TRADE_CALCULATE_LOG_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_CALCULATE_LOG_LIST req)
    {
        var reply = new TRADE_CLIENT_PURCHASE_LOG_LIST();

        if (ctx.Session.CharacterId is { } me)
        {
            var purchases = await trade.PurchaseLogAsync(me);
            reply.PurchaseLogList.AddRange(purchases.Select(TradeService.Register));
        }

        await ctx.SendAsync(PacketType.TradeClientPurchaseLogList, reply);
    }
}
