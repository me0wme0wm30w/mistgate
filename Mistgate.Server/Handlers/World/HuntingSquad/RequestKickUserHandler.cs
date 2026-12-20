using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.HuntingSquad;

/// <summary>
/// CLIENT_WORLD_REQUEST_KICK_USER -> leader removes a member (who may not re-enter) (server state only: the client
/// ignores hunting squad replies).
/// </summary>
[Packet(PacketType.ClientWorldRequestKickUser)]
public sealed class RequestKickUserHandler(HuntingSquadService squads) : PacketHandler<CLIENT_WORLD_REQUEST_KICK_USER>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQUEST_KICK_USER req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return Task.CompletedTask;

        var targetId = (long)req.KickUserUid;
        var (result, squad) = squads.Led(characterId, (long)req.HuntingSquadUid);

        // The leader cannot kick themselves, and the target must actually be in the squad.
        if (squad is not null && (targetId == characterId || !squads.Registry.Leave(squad, targetId, kicked: true)))
        {
            result = (int)PacketError.HuntingSquadNotMember;
        }

        ctx.Log.LogInformation(
            "hunting squad {Uid} kick {Target}: {Result}",
            req.HuntingSquadUid,
            req.KickUserUid,
            (PacketError)result);

        return Task.CompletedTask;
    }
}
