using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Trade;

/// <summary>
/// CLIENT_TRADE_REGISTER_LIST -> TRADE_CLIENT_REGISTER_LIST: the caller's listings (on sale, expired, sold awaiting
/// collection).
/// </summary>
[Packet(PacketType.ClientTradeRegisterList)]
public sealed class RegisterListHandler(TradeService trade) : PacketHandler<CLIENT_TRADE_REGISTER_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_REGISTER_LIST req)
    {
        var reply = new TRADE_CLIENT_REGISTER_LIST();

        if (ctx.Session.CharacterId is { } me)
        {
            var listings = await trade.MineAsync(me);
            reply.RegisterList.AddRange(listings.Select(TradeService.Register));
        }

        await ctx.SendAsync(PacketType.TradeClientRegisterList, reply);
    }
}
