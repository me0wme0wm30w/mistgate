using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Block;

/// <summary>
/// CLIENT_CHATTING_BLOCK_LIST -> BLOCK_LIST_START + BLOCK_LIST {blocked characters} + BLOCK_LIST_END.
/// </summary>
[Packet(PacketType.ClientChattingBlockList)]
public sealed class BlockListHandler(ChatService chat, PresenceService presence)
    : PacketHandler<CLIENT_CHATTING_BLOCK_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_BLOCK_LIST req)
    {
        await ctx.SendAsync(PacketType.ChattingClientBlockListStart, new CHATTING_CLIENT_BLOCK_LIST_START());

        if (ctx.Session.CharacterId is { } characterId)
        {
            var blocks = await chat.BlockListAsync(characterId);
            var blockedCharacters = await presence.ManyAsync(blocks.Select(block => block.BlockedId));
            var charactersById = blockedCharacters.ToDictionary(character => character.Id);

            var list = new CHATTING_CLIENT_BLOCK_LIST();
            foreach (var block in blocks)
            {
                if (charactersById.TryGetValue(block.BlockedId, out var character))
                {
                    list.BlockUserList.Add(ChatService.BlockInfo(character));
                }
            }

            await ctx.SendAsync(PacketType.ChattingClientBlockList, list);
        }

        await ctx.SendAsync(PacketType.ChattingClientBlockListEnd, new CHATTING_CLIENT_BLOCK_LIST_END());
    }
}
