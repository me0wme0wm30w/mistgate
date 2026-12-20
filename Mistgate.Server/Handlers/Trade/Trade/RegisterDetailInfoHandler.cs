using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Trade;

/// <summary>
/// CLIENT_TRADE_REGISTER_DETAIL_INFO -> TRADE_CLIENT_REGISTER_DETAIL_INFO: full item detail of a listing.
/// </summary>
[Packet(PacketType.ClientTradeRegisterDetailInfo)]
public sealed class RegisterDetailInfoHandler(TradeService trade) : PacketHandler<CLIENT_TRADE_REGISTER_DETAIL_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_REGISTER_DETAIL_INFO req)
    {
        var listing = await trade.FindAsync((long)req.TradeUid);

        var reply = new TRADE_CLIENT_REGISTER_DETAIL_INFO();
        if (listing is not null)
        {
            reply.TradeItemInfo = TradeService.Detail(listing);
        }

        await ctx.SendAsync(PacketType.TradeClientRegisterDetailInfo, reply);
    }
}
