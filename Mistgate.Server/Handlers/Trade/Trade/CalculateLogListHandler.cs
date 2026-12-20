using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Trade;

/// <summary>
/// CLIENT_TRADE_CALCULATE_LOG_LIST -> TRADE_CLIENT_CALCULATE_LIST: the caller's sales (sold and collected).
/// </summary>
[Packet(PacketType.ClientTradeCalculateLogList)]
public sealed class CalculateLogListHandler(TradeService trade) : PacketHandler<CLIENT_TRADE_CALCULATE_LOG_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_CALCULATE_LOG_LIST req)
    {
        var reply = new TRADE_CLIENT_CALCULATE_LIST();

        if (ctx.Session.CharacterId is { } me)
        {
            var sales = await trade.SalesLogAsync(me);
            reply.CalculateLogList.AddRange(sales.Select(TradeService.Register));
        }

        await ctx.SendAsync(PacketType.TradeClientCalculateList, reply);
    }
}
