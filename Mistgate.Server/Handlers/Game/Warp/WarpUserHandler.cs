using Mistgate.Game.Items;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Warp;

/// <summary>
/// CLIENT_GAME_WARP_USER {stage_id, loc}: warp to a stage/position (map teleport). A zero position means "the stage's
/// arrival point". A destination on a map waypoint (WAYPOINT_&lt;stage&gt;) costs its teleport scroll, or else its
/// currency
/// cost. Answered by the warp flow (GAME_CLIENT_WARP_READY, plus the item/currency change pushes) or
/// GAME_CLIENT_WARP_FAIL.
/// </summary>
[Packet(PacketType.ClientGameWarpUser)]
public sealed class WarpUserHandler(WarpService warps, ItemOpsService itemOps) : PacketHandler<_packet_c_warpUser>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_warpUser req)
    {
        var stage = (int)req.StageId;
        var target = Destination(stage, req.Loc);
        var changes = new ItemChanges();

        var error = 0;
        if (req.Loc is { } destination
            && ctx.Session.CharacterId is { } characterId
            && warps.WaypointAt(stage, destination.X, destination.Y) is { } waypoint)
        {
            error = await warps.ChargeWaypointAsync(characterId, waypoint, itemOps, changes);
        }

        if (error == 0)
        {
            error = await warps.WarpAsync(ctx, target);
        }

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail
            {
                WarpUserUid = (ulong)(ctx.Session.CharacterId ?? 0),
                FailReason = error,
            };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
            return;
        }

        if (changes.Stacks.Count > 0 || changes.Costs.Count > 0)
        {
            await itemOps.SaveAsync();
            await ItemOpsService.PushAsync(ctx, changes);
        }
    }

    private WarpTarget Destination(int stage, _vector3? location)
    {
        if (location is { } position && (position.X != 0 || position.Y != 0 || position.Z != 0))
        {
            return new WarpTarget(stage, position.X, position.Y, position.Z);
        }

        return warps.StartOf(stage) ?? new WarpTarget(stage, 0, 0, 0);
    }
}
