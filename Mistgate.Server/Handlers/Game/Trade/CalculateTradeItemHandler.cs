using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Trade;

/// <summary>
/// CLIENT_GAME_CALCULATE_TRADE_ITEM -> collects the proceeds of sold listings; GAME_CLIENT_CALCULATE_TRADE_ITEM {new
/// balances}.
/// </summary>
[Packet(PacketType.ClientGameCalculateTradeItem)]
public sealed class CalculateTradeItemHandler(TradeService trade) : PacketHandler<CLIENT_GAME_CALCULATE_TRADE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CALCULATE_TRADE_ITEM req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var (result, balances) = await trade.CalculateAsync(me, req.TradeUidList);

        var reply = new GAME_CLIENT_CALCULATE_TRADE_ITEM { Result = result };
        reply.CostList.AddRange(balances);

        await ctx.SendAsync(PacketType.GameClientCalculateTradeItem, reply);
    }
}
