using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Chatting;

/// <summary>
/// CLIENT_CHATTING_DELETE_WHISPER -> hides the conversation with the target from the whisper list;
/// CHATTING_CLIENT_DELETE_WHISPER.
/// </summary>
[Packet(PacketType.ClientChattingDeleteWhisper)]
public sealed class DeleteWhisperHandler(ChatService chat) : PacketHandler<CLIENT_CHATTING_DELETE_WHISPER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_DELETE_WHISPER req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var deleted = await chat.DeleteConversationAsync(characterId, (long)req.TargetUserUid);

        await ctx.SendAsync(PacketType.ChattingClientDeleteWhisper, new CHATTING_CLIENT_DELETE_WHISPER
        {
            Result = deleted > 0 ? 0u : (uint)PacketError.ChattingNotExistWhisperUser,
            TargetUserUid = req.TargetUserUid,
        });
    }
}
