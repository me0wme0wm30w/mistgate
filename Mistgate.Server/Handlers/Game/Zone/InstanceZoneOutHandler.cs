using Mistgate.Game.Instances;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Zone;

/// <summary>
/// CLIENT_GAME_INSTANCE_ZONE_OUT: leave the current instance (its membership ends) and go back to the saved escape
/// position, else the stage's return location (<see cref="InstanceExitService.LeaveAsync"/>). GAME_CLIENT_WARP_FAIL on
/// failure.
/// </summary>
[Packet(PacketType.ClientGameInstanceZoneOut)]
public sealed class InstanceZoneOutHandler(InstanceExitService instances) : PacketHandler<_packet_c_instance_zone_out>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_instance_zone_out req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var error = await instances.LeaveAsync(ctx);

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail { WarpUserUid = (ulong)characterId, FailReason = error };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
        }
    }
}
