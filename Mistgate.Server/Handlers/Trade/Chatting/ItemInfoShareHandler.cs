using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Chatting;

/// <summary>
/// CLIENT_TRADE_ITEM_INFO_SHARE -> broadcasts an exchange listing link (share_type trade, msg =
/// tradeUid:itemIndex:smelting)
/// on the channel.
/// </summary>
[Packet(PacketType.ClientTradeItemInfoShare)]
public sealed class ItemInfoShareHandler(TradeService trade, PresenceService presence, ChatService chat)
    : PacketHandler<CLIENT_TRADE_ITEM_INFO_SHARE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_ITEM_INFO_SHARE req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await trade.FindAsync((long)req.TradeUid) is not { } listing) return;

        var link = $"{listing.Id}:{listing.ItemIndex}:{listing.SmeltingLevel}";
        await chat.BroadcastAsync(me, req.ChattingType, link, shareType: ChatShareType.Trade);
    }
}
