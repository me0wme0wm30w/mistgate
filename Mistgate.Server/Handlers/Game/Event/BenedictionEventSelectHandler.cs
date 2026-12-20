using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_BENEDICTION_EVENT_SELECT {UserEventTid, BenedictionTid} -> burns the incense item, grants Reward_Item
/// -> GAME_CLIENT_BENEDICTION_EVENT_SELECT.
/// </summary>
[Packet(PacketType.ClientGameBenedictionEventSelect)]
public sealed class BenedictionEventSelectHandler(BenedictionEventService benedictions)
    : PacketHandler<CLIENT_GAME_BENEDICTION_EVENT_SELECT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BENEDICTION_EVENT_SELECT req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, eventData) =
            await benedictions.BenedictionSelectAsync(characterId, req.UserEventTid, req.BenedictionTid);

        var reply = new GAME_CLIENT_BENEDICTION_EVENT_SELECT
        {
            Result = result,
            EventData = eventData,
            DeleteItem = bag.FirstStack,
        };
        reply.UpdateItems.AddRange(bag.ItemViews);
        reply.GetItems.AddRange(bag.Granted);

        await ctx.SendAsync(PacketType.GameClientBenedictionEventSelect, reply);
    }
}
