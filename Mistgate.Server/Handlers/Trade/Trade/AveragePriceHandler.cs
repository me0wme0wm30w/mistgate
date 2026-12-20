using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Trade;

/// <summary>
/// CLIENT_TRADE_AVERAGE_PRICE -> TRADE_CLIENT_AVERAGE_PRICE: 7-day and yesterday's average unit price of completed
/// sales.
/// </summary>
[Packet(PacketType.ClientTradeAveragePrice)]
public sealed class AveragePriceHandler(TradeService trade) : PacketHandler<CLIENT_TRADE_AVERAGE_PRICE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_AVERAGE_PRICE req)
    {
        var (costType, weekAverage, yesterdayAverage) = await trade.AveragePriceAsync((int)req.ItemTid);

        var reply = new TRADE_CLIENT_AVERAGE_PRICE
        {
            ItemTid = req.ItemTid,
            CostType = costType,
            CostValue = (float)weekAverage,
            YesterdayAvgValue = (float)yesterdayAverage,
        };
        await ctx.SendAsync(PacketType.TradeClientAveragePrice, reply);
    }
}
