using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_BENEDICTION_EVENT_DATA {UserEventTid} -> GAME_CLIENT_BENEDICTION_EVENT_DATA: USEREVENT_BENEDICTION slots
/// with used flags.
/// </summary>
[Packet(PacketType.ClientGameBenedictionEventData)]
public sealed class BenedictionEventDataHandler(BenedictionEventService benedictions)
    : PacketHandler<CLIENT_GAME_BENEDICTION_EVENT_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BENEDICTION_EVENT_DATA req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = new GAME_CLIENT_BENEDICTION_EVENT_DATA { Result = 0 };
        reply.BenedictionList.AddRange(await benedictions.BenedictionListAsync(characterId, req.UserEventTid));

        await ctx.SendAsync(PacketType.GameClientBenedictionEventData, reply);
    }
}
