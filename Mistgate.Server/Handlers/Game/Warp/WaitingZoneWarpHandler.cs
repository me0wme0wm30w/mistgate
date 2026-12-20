using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Warp;

/// <summary>
/// CLIENT_GAME_WAITING_ZONE_WARP {location_id}: enter a zone after its waiting queue (WARP_LOCATION id).
/// </summary>
[Packet(PacketType.ClientGameWaitingZoneWarp)]
public sealed class WaitingZoneWarpHandler(WarpService warps) : PacketHandler<CLIENT_GAME_WAITING_ZONE_WARP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WAITING_ZONE_WARP req)
    {
        var target = warps.Location((int)req.LocationId);
        var error = target is null ? (int)PacketError.WarpWrongLocationId : await warps.WarpAsync(ctx, target);

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail
            {
                WarpUserUid = (ulong)(ctx.Session.CharacterId ?? 0),
                FailReason = error,
            };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
        }
    }
}
