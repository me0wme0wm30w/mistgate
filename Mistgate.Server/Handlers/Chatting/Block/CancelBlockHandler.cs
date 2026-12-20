using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Block;

/// <summary>
/// CLIENT_CHATTING_CANCEL_BLOCK -> removes the character from the block list; CHATTING_CLIENT_CANCEL_BLOCK.
/// </summary>
[Packet(PacketType.ClientChattingCancelBlock)]
public sealed class CancelBlockHandler(ChatService chat) : PacketHandler<CLIENT_CHATTING_CANCEL_BLOCK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_CANCEL_BLOCK req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var result = await chat.CancelBlockAsync(characterId, (long)req.BlockUserUid);

        await ctx.SendAsync(PacketType.ChattingClientCancelBlock, new CHATTING_CLIENT_CANCEL_BLOCK
        {
            BlockUserUid = req.BlockUserUid,
            Result = (uint)result,
        });
    }
}
