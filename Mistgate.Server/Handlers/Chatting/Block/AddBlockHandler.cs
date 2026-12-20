using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Block;

/// <summary>
/// CLIENT_CHATTING_ADD_BLOCK -> adds the named character to the chat block list; CHATTING_CLIENT_ADD_BLOCK.
/// </summary>
[Packet(PacketType.ClientChattingAddBlock)]
public sealed class AddBlockHandler(ChatService chat) : PacketHandler<CLIENT_CHATTING_ADD_BLOCK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_ADD_BLOCK req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, target) = await chat.AddBlockAsync(characterId, req.BlockUserName);
        var blockedUser = target is null
            ? new _block_user_info { BlockUserName = req.BlockUserName }
            : ChatService.BlockInfo(target);

        await ctx.SendAsync(PacketType.ChattingClientAddBlock, new CHATTING_CLIENT_ADD_BLOCK
        {
            Result = (uint)result,
            BlockUserInfo = blockedUser,
        });
    }
}
