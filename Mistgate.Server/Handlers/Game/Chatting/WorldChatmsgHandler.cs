using Mistgate.Domain.Items;
using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Chatting;

/// <summary>
/// CLIENT_GAME_WORLD_CHATMSG -> consumes the world-chat item (when given) and broadcasts on the world channel to every
/// online player of the world.
/// </summary>
[Packet(PacketType.ClientGameWorldChatmsg)]
public sealed class WorldChatmsgHandler(PresenceService presence, ChatService chat, InventoryService inventory)
    : PacketHandler<CLIENT_GAME_WORLD_CHATMSG>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WORLD_CHATMSG req)
    {
        if (presence.Me(ctx) is not { } player || string.IsNullOrWhiteSpace(req.Msg))
        {
            return;
        }

        if (req.ChattingItemUid != 0)
        {
            var item = await inventory.FindAsync(player.CharacterId, (long)req.ChattingItemUid);
            if (item is null || !inventory.Consume(item))
            {
                ctx.Log.LogInformation(
                    "world chat from {Name} refused: chat item {Uid} missing",
                    player.Name,
                    req.ChattingItemUid);
                return;
            }

            await inventory.SaveAsync();
            await SendTicketStackAsync(ctx, item);
        }

        await chat.BroadcastAsync(player, ChatChannel.World, req.Msg);
    }

    /// <summary>The chat ticket's stack after the use (count 0 = used up), so the bag shows it.</summary>
    private static Task SendTicketStackAsync(PacketContext ctx, InventoryItem ticket)
    {
        var changes = new ItemChanges();
        changes.AddStack(ticket);

        return ItemOpsService.PushAsync(ctx, changes);
    }
}
