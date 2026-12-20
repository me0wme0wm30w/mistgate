using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Chatting;

/// <summary>
/// CLIENT_CHATTING_WHISPER -> persists the line and delivers GAME_CLIENT_CHATMSG (whisper channel) to sender and
/// receiver (if online and not blocking).
/// </summary>
[Packet(PacketType.ClientChattingWhisper)]
public sealed class WhisperHandler(PresenceService presence, ChatService chat) : PacketHandler<CLIENT_CHATTING_WHISPER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_WHISPER req)
    {
        if (ctx.Session.CharacterId is not { } characterId || string.IsNullOrWhiteSpace(req.Msg))
        {
            return;
        }

        var sender = await presence.CharacterAsync(characterId);
        var target = req.ReceiveUserUid != 0
            ? await presence.CharacterAsync((long)req.ReceiveUserUid)
            : await presence.ByNameAsync(req.ReceiveUserName);

        if (sender is null || target is null)
        {
            ctx.Log.LogInformation(
                "whisper to {Name}/{Uid}: no such character",
                req.ReceiveUserName,
                req.ReceiveUserUid);
            return;
        }

        var result = await chat.WhisperAsync(sender, target, req.Msg);
        if (result != 0)
        {
            ctx.Log.LogInformation(
                "whisper {From} -> {To} refused ({Error})",
                sender.Name,
                target.Name,
                (PacketError)result);
        }
    }
}
