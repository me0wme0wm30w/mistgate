using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Chatting;

/// <summary>
/// CLIENT_CHATTING_REQUEST_WHISPER_USER_INFO -> CHATTING_CLIENT_WHISPER_USER_INFO_RESULT: the whisper target by uid or
/// name.
/// </summary>
[Packet(PacketType.ClientChattingRequestWhisperUserInfo)]
public sealed class RequestWhisperUserInfoHandler(PresenceService presence, ChatService chat)
    : PacketHandler<CLIENT_CHATTING_REQUEST_WHISPER_USER_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_REQUEST_WHISPER_USER_INFO req)
    {
        var target = req.WhisperUserUid != 0
            ? await presence.CharacterAsync((long)req.WhisperUserUid)
            : await presence.ByNameAsync(req.WhisperUserName);

        var reply = new CHATTING_CLIENT_WHISPER_USER_INFO_RESULT();
        if (target is null || target.Id == ctx.Session.CharacterId)
        {
            reply.Result = (uint)PacketError.ChattingNotExistWhisperUser;
        }
        else if (ctx.Session.CharacterId is { } characterId && await chat.IsBlockedAsync(characterId, target.Id))
        {
            reply.Result = (uint)PacketError.ChattingWhisperFailTargetIsBlockUser;
        }

        if (target is not null)
        {
            reply.WhisperUserInfo = ChatService.Header(target, card: await chat.CardAsync(target.Id));
        }

        await ctx.SendAsync(PacketType.ChattingClientWhisperUserInfoResult, reply);
    }
}
