using Mistgate.Game.Characters;
using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HuntingSquad;

/// <summary>
/// CLIENT_GAME_CREATE_HUNTING_SQUAD -> creates a squad led by the caller (server state only: the client ignores hunting
/// squad replies).
/// </summary>
[Packet(PacketType.ClientGameCreateHuntingSquad)]
public sealed class CreateHuntingSquadHandler(HuntingSquadService squads, PresenceService presence)
    : PacketHandler<CLIENT_GAME_CREATE_HUNTING_SQUAD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CREATE_HUNTING_SQUAD req)
    {
        if (presence.Me(ctx) is not { } player)
        {
            return;
        }

        var (result, squad) = await squads.CreateAsync(player, req.HuntingSquadAttribute);

        ctx.Log.LogInformation(
            "hunting squad create by {Name}: {Result} {Uid}",
            player.Name,
            (PacketError)result,
            squad?.Uid);
    }
}
