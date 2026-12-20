using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_USER_EVENT_INFO -> GAME_CLIENT_USER_EVENT_INFO: every open USER_EVENT with steps/rewards, roulette
/// states, daily first access.
/// </summary>
[Packet(PacketType.ClientGameUserEventInfo)]
public sealed class UserEventInfoHandler(UserEventService events, RouletteEventService roulette)
    : PacketHandler<CLIENT_GAME_USER_EVENT_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_USER_EVENT_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = new GAME_CLIENT_USER_EVENT_INFO
        {
            DailyFirstAccess = await events.DailyFirstAccessAsync(characterId),
        };
        reply.EventInfoList.AddRange(await events.AllAsync(characterId));
        reply.EventRouletteInfo.AddRange(await roulette.RouletteAllAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientUserEventInfo, reply);
    }
}
