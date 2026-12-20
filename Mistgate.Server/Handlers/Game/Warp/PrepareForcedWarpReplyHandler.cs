using Mistgate.Game.Characters;
using Mistgate.Game.Instances;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Warp;

/// <summary>
/// CLIENT_GAME_PREPARE_FORCED_WARP_REPLY: the client's acknowledgement of GAME_CLIENT_PREPARE_FORCED_WARP (the warning
/// that
/// the content it is in is closing and it will be moved out). On the acknowledgement the server performs the forced
/// warp:
/// out of the instance to the saved escape position / STAGE.ReturnWarpLocation (InstanceExitService.LeaveAsync),
/// failures
/// as GAME_CLIENT_WARP_FAIL. In the open world there is nothing to be moved out of, so the reply is ignored. The
/// request has
/// no message of its own and is decoded as the warp acknowledgement _packet_c_warpZone {uid, uid_um, zone_unique}.
/// </summary>
[Packet(PacketType.ClientGamePrepareForcedWarpReply)]
public sealed class PrepareForcedWarpReplyHandler(
    InstanceExitService instances,
    InstanceRegistry registry,
    WarpService warps,
    CharacterService characters)
    : PacketHandler<_packet_c_warpZone>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_warpZone req)
    {
        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            return;
        }

        if (registry.Of(characterId) is null && !warps.IsInstance(character.Location.StageId))
        {
            ctx.Log.LogDebug(
                "forced warp reply from {Name} in the open world (stage {Stage}): nothing to leave",
                character.Name,
                character.Location.StageId);
            return;
        }

        var error = await instances.LeaveAsync(ctx);

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail { WarpUserUid = (ulong)characterId, FailReason = error };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
        }
    }
}
