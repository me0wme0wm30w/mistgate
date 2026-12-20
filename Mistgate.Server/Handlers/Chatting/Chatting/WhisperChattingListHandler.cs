using Mistgate.Game;
using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Chatting;

/// <summary>
/// CLIENT_CHATTING_WHISPER_CHATTING_LIST -> WHISPER_CHATTING_LIST_START + WHISPER_CHATTING_LIST {history with the
/// target} + _END.
/// </summary>
[Packet(PacketType.ClientChattingWhisperChattingList)]
public sealed class WhisperChattingListHandler(ChatService chat, PresenceService presence)
    : PacketHandler<CLIENT_CHATTING_WHISPER_CHATTING_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_WHISPER_CHATTING_LIST req)
    {
        await ctx.SendAsync(
            PacketType.ChattingClientWhisperChattingListStart,
            new CHATTING_CLIENT_WHISPER_CHATTING_LIST_START { TargetUserUid = req.TargetUserUid });

        if (ctx.Session.CharacterId is { } characterId
            && await presence.CharacterAsync((long)req.TargetUserUid) is { } target
            && await presence.CharacterAsync(characterId) is { } self)
        {
            var cards = new Dictionary<long, SocialCard>
            {
                [characterId] = await chat.CardAsync(characterId),
                [target.Id] = await chat.CardAsync(target.Id),
            };
            var list = new CHATTING_CLIENT_WHISPER_CHATTING_LIST
            {
                TargetUserUid = req.TargetUserUid,
                TargetUserProfile = cards[target.Id].Profile,
                RegDate = UnixTime.Seconds(target.CreatedAt),
            };

            foreach (var message in await chat.HistoryAsync(characterId, target.Id))
            {
                var sender = message.SenderId == characterId ? self : target;
                list.ChatmsgInfo.Add(new _save_whisper_chatmsg_info
                {
                    ChatHeader = ChatService.Header(sender, at: message.SentAt, card: cards[sender.Id]),
                    Msg = message.Message,
                    Type = ChatChannel.Whisper,
                    SendUserUid = message.SenderId,
                    RecvUserUid = message.ReceiverId,
                });
            }

            await ctx.SendAsync(PacketType.ChattingClientWhisperChattingList, list);
        }

        await ctx.SendAsync(
            PacketType.ChattingClientWhisperChattingListEnd,
            new CHATTING_CLIENT_WHISPER_CHATTING_LIST_END { TargetUserUid = req.TargetUserUid });
    }
}
