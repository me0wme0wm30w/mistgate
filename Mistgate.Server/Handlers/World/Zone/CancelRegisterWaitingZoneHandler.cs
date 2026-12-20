using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Zone;

/// <summary>
/// CLIENT_WORLD_CANCEL_REGISTER_WAITING_ZONE: leave the waiting queue. No queue is kept (zones never fill), so confirm
/// with WORLD_CLIENT_CANCEL_ALL_WAITING_ZONE.
/// </summary>
[NoServerEffect("No waiting queue exists: REGISTER_WAITING_ZONE warps immediately, so the cancel only needs its confirmation.")]
[Packet(PacketType.ClientWorldCancelRegisterWaitingZone)]
public sealed class CancelRegisterWaitingZoneHandler : PacketHandler<CLIENT_WORLD_CANCEL_REGISTER_WAITING_ZONE>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_CANCEL_REGISTER_WAITING_ZONE req)
    {
        var confirmation = new WORLD_CLIENT_CANCEL_ALL_WAITING_ZONE { ErrorId = 0 };

        return ctx.SendAsync(PacketType.WorldClientCancelAllWaitingZone, confirmation);
    }
}
