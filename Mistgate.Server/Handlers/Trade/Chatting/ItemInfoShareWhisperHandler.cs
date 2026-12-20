using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Chatting;

/// <summary>
/// CLIENT_TRADE_ITEM_INFO_SHARE_WHISPER -> whispers an exchange listing link to the receiver;
/// CHATTING_CLIENT_ITEM_INFO_SHARE_WHISPER to the sender.
/// </summary>
[Packet(PacketType.ClientTradeItemInfoShareWhisper)]
public sealed class ItemInfoShareWhisperHandler(TradeService trade, PresenceService presence, ChatService chat)
    : PacketHandler<CLIENT_TRADE_ITEM_INFO_SHARE_WHISPER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_ITEM_INFO_SHARE_WHISPER req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var listing = await trade.FindAsync((long)req.TradeUid);
        var sender = await presence.CharacterAsync(me);
        var receiver = await presence.CharacterAsync((long)req.ReceiveUserUid);
        if (listing is null || sender is null || receiver is null) return;

        var link = $"{listing.Id}:{listing.ItemIndex}:{listing.SmeltingLevel}";
        if (await chat.WhisperAsync(sender, receiver, link, ChatShareType.Trade) != 0) return;

        var reply = new CHATTING_CLIENT_ITEM_INFO_SHARE_WHISPER
        {
            ReceiveUserUid = req.ReceiveUserUid,
            Msg = link,
            ShareType = (uint)ChatShareType.Trade,
        };
        await ctx.SendAsync(PacketType.ChattingClientItemInfoShareWhisper, reply);
    }
}
