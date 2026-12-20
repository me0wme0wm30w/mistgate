using Mistgate.Domain.Items;
using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Chatting;

/// <summary>
/// CLIENT_GAME_ITEM_INFO_SHARE -> broadcasts an item link (share_type 1, msg = item uid:item index:smelting) on the
/// chosen channel.
/// </summary>
[Packet(PacketType.ClientGameItemInfoShare)]
public sealed class ItemInfoShareHandler(PresenceService presence, ChatService chat, InventoryService inventory)
    : PacketHandler<CLIENT_GAME_ITEM_INFO_SHARE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_INFO_SHARE req)
    {
        if (presence.Me(ctx) is not { } player)
        {
            return;
        }

        var item = await inventory.FindAsync(player.CharacterId, (long)req.ShareItemUid);
        if (item is null)
        {
            ctx.Log.LogInformation("item share from {Name}: item {Uid} not found", player.Name, req.ShareItemUid);
            return;
        }

        // World chat costs a chat item when the client names one.
        if (req.ChattingType == ChatChannel.World && req.ChattingItemUid != 0)
        {
            var ticket = await inventory.FindAsync(player.CharacterId, (long)req.ChattingItemUid);
            if (ticket is null || !inventory.Consume(ticket))
            {
                return;
            }

            await inventory.SaveAsync();
            await SendTicketStackAsync(ctx, ticket);
        }

        var link = $"{item.Id}:{item.ItemIndex}:{item.SmeltingLevel}";
        await chat.BroadcastAsync(player, req.ChattingType, link, shareType: ChatShareType.Item);
    }

    /// <summary>The chat ticket's stack after the use (count 0 = used up), so the bag shows it.</summary>
    private static Task SendTicketStackAsync(PacketContext ctx, InventoryItem ticket)
    {
        var changes = new ItemChanges();
        changes.AddStack(ticket);

        return ItemOpsService.PushAsync(ctx, changes);
    }
}
