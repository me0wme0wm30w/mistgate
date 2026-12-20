using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_PAINTING_EVENT_PROCESS {UserEventId} -> hands in the painting pieces, grants first/repeat reward
/// -> GAME_CLIENT_PAINTING_EVENT_PROCESS.
/// </summary>
[Packet(PacketType.ClientGamePaintingEventProcess)]
public sealed class PaintingEventProcessHandler(UserEventService events, PaintingEventService paintings)
    : PacketHandler<CLIENT_GAME_PAINTING_EVENT_PROCESS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PAINTING_EVENT_PROCESS req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag) = await paintings.PaintingAsync(characterId, req.UserEventId);

        var reply = new GAME_CLIENT_PAINTING_EVENT_PROCESS { Result = result };
        if (events.Event(req.UserEventId) is { } userEvent)
        {
            reply.EventInfo = await events.ViewAsync(characterId, userEvent);
        }

        reply.DeleteItem.AddRange(bag.StackViews);
        reply.RewardItemInfo.AddRange(bag.Granted);
        reply.ChangeItemInfo.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientPaintingEventProcess, reply);
    }
}
