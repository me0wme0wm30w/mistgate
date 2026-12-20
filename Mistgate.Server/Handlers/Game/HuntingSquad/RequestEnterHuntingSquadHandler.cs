using Mistgate.Game.Characters;
using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HuntingSquad;

/// <summary>
/// CLIENT_GAME_REQUEST_ENTER_HUNTING_SQUAD -> joins an open squad (server state only: the client ignores hunting squad
/// replies).
/// </summary>
[Packet(PacketType.ClientGameRequestEnterHuntingSquad)]
public sealed class RequestEnterHuntingSquadHandler(HuntingSquadService squads, PresenceService presence)
    : PacketHandler<CLIENT_GAME_REQUEST_ENTER_HUNTING_SQUAD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_ENTER_HUNTING_SQUAD req)
    {
        if (presence.Me(ctx) is not { } player)
        {
            return;
        }

        var result = await squads.RequestEnterAsync(player, (long)req.RequestEnterHuntingSquadUid);

        ctx.Log.LogInformation(
            "hunting squad {Uid} enter by {Name}: {Result}",
            req.RequestEnterHuntingSquadUid,
            player.Name,
            (PacketError)result);
    }
}
