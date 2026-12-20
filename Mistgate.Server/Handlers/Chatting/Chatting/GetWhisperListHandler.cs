using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Chatting;

/// <summary>
/// CLIENT_CHATTING_GET_WHISPER_LIST -> NOTIFY_GET_WHISPER_LIST_START + NOTIFY_GET_WHISPER_LIST {whisper partners} +
/// _END.
/// </summary>
[Packet(PacketType.ClientChattingGetWhisperList)]
public sealed class GetWhisperListHandler(ChatService chat, PresenceService presence)
    : PacketHandler<CLIENT_CHATTING_GET_WHISPER_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_GET_WHISPER_LIST req)
    {
        await ctx.SendAsync(
            PacketType.ChattingClientNotifyGetWhisperListStart,
            new CHATTING_CLIENT_NOTIFY_GET_WHISPER_LIST_START());

        if (ctx.Session.CharacterId is { } characterId)
        {
            var partners = await chat.PartnersAsync(characterId);
            var partnerCharacters = await presence.ManyAsync(partners.Select(partner => partner.PartnerId));
            var charactersById = partnerCharacters.ToDictionary(character => character.Id);

            var list = new CHATTING_CLIENT_NOTIFY_GET_WHISPER_LIST();
            foreach (var (partnerId, lastMessageAt) in partners)
            {
                if (charactersById.TryGetValue(partnerId, out var character))
                {
                    list.WhisperList.Add(ChatService.SearchInfo(character, lastMessageAt));
                }
            }

            await ctx.SendAsync(PacketType.ChattingClientNotifyGetWhisperList, list);
        }

        await ctx.SendAsync(
            PacketType.ChattingClientNotifyGetWhisperListEnd,
            new CHATTING_CLIENT_NOTIFY_GET_WHISPER_LIST_END());
    }
}
