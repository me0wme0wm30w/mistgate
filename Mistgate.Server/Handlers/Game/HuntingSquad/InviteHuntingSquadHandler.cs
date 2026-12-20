using Mistgate.Game.Characters;
using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HuntingSquad;

/// <summary>
/// CLIENT_GAME_INVITE_HUNTING_SQUAD -> records the invite (server state only: the client ignores hunting squad replies).
/// </summary>
[Packet(PacketType.ClientGameInviteHuntingSquad)]
public sealed class InviteHuntingSquadHandler(HuntingSquadService squads, PresenceService presence)
    : PacketHandler<CLIENT_GAME_INVITE_HUNTING_SQUAD>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_INVITE_HUNTING_SQUAD req)
    {
        if (presence.Me(ctx) is not { } player)
        {
            return Task.CompletedTask;
        }

        var result = squads.Invite(player, (long)req.InviteUserUid);

        ctx.Log.LogInformation(
            "hunting squad invite {Name} -> {Target}: {Result}",
            player.Name,
            req.InviteUserUid,
            (PacketError)result);

        return Task.CompletedTask;
    }
}
