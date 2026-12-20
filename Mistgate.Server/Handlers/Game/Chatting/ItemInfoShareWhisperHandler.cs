using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Chatting;

/// <summary>
/// CLIENT_GAME_ITEM_INFO_SHARE_WHISPER -> CHATTING_CLIENT_ITEM_INFO_SHARE_WHISPER to the sender, and the item link
/// whispered to the receiver.
/// </summary>
[Packet(PacketType.ClientGameItemInfoShareWhisper)]
public sealed class ItemInfoShareWhisperHandler(PresenceService presence, ChatService chat, InventoryService inventory)
    : PacketHandler<CLIENT_GAME_ITEM_INFO_SHARE_WHISPER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_INFO_SHARE_WHISPER req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var sender = await presence.CharacterAsync(characterId);
        var target = await presence.CharacterAsync((long)req.ReceiveUserUid);
        var item = await inventory.FindAsync(characterId, (long)req.ShareItemUid);
        if (sender is null || target is null || item is null)
        {
            return;
        }

        var link = $"{item.Id}:{item.ItemIndex}:{item.SmeltingLevel}";
        if (await chat.WhisperAsync(sender, target, link, ChatShareType.Item) != 0)
        {
            return;
        }

        await ctx.SendAsync(PacketType.ChattingClientItemInfoShareWhisper, new CHATTING_CLIENT_ITEM_INFO_SHARE_WHISPER
        {
            ReceiveUserUid = req.ReceiveUserUid,
            Msg = link,
            ShareType = (uint)ChatShareType.Item,
        });
    }
}
