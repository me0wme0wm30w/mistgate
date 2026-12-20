using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HuntingSquad;

/// <summary>
/// CLIENT_GAME_REQUEST_LEAVE_HUNTING_SQUAD -> leaves the squad (leadership passes on, empty squads close) (server state
/// only: the client ignores hunting squad replies).
/// </summary>
[Packet(PacketType.ClientGameRequestLeaveHuntingSquad)]
public sealed class RequestLeaveHuntingSquadHandler(HuntingSquadService squads)
    : PacketHandler<CLIENT_GAME_REQUEST_LEAVE_HUNTING_SQUAD>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_LEAVE_HUNTING_SQUAD req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return Task.CompletedTask;
        }

        var result = squads.Leave(characterId);

        ctx.Log.LogInformation("hunting squad leave by {Id}: {Result}", characterId, (PacketError)result);

        return Task.CompletedTask;
    }
}
