using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Zone;

/// <summary>
/// CLIENT_WORLD_REGISTER_WAITING_ZONE {location_id}: queue for a crowded zone. Zones never fill up here, so the
/// character is warped straight to the WARP_LOCATION; WORLD_CLIENT_REGISTER_WAITING_ZONE_FAIL when it is invalid.
/// </summary>
[Packet(PacketType.ClientWorldRegisterWaitingZone)]
public sealed class RegisterWaitingZoneHandler(WarpService warps) : PacketHandler<CLIENT_WORLD_REGISTER_WAITING_ZONE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REGISTER_WAITING_ZONE req)
    {
        var target = warps.Location((int)req.LocationId);
        var error = target is null
            ? (int)PacketError.WarpWrongLocationId
            : await warps.WarpAsync(ctx, target, (uint)Math.Max(0, req.WarpMethod), req.WarpArg);

        if (error == 0) return;

        var fail = new WORLD_CLIENT_REGISTER_WAITING_ZONE_FAIL { ErrorId = error };
        await ctx.SendAsync(PacketType.WorldClientRegisterWaitingZoneFail, fail);
    }
}
