using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.WorldEvent;

/// <summary>
/// CLIENT_GAME_EVENT_REPEAT (no own reply): repeat events (USER_EVENT_REPEAT) roll over -> refreshed
/// GAME_CLIENT_USER_EVENT_INFO push.
/// </summary>
[Packet(PacketType.ClientGameEventRepeat)]
public sealed class EventRepeatHandler(UserEventService events, RouletteEventService roulette)
    : PacketHandler<CLIENT_GAME_EVENT_REPEAT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EVENT_REPEAT req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var reply = new GAME_CLIENT_USER_EVENT_INFO { DailyFirstAccess = 0 };
        reply.EventInfoList.AddRange(await events.AllAsync(characterId));
        reply.EventRouletteInfo.AddRange(await roulette.RouletteAllAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientUserEventInfo, reply);
    }
}
