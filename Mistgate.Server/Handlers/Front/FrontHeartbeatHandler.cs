using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

/// <summary>
/// CLIENT_FRONT_HEARTBEAT -> FRONT_CLIENT_HEARTBEAT. Heartbeats are answered although the packet map does not list them
/// as received (the client treats them as keep-alive), like GAME/GATEWAY heartbeats.
/// </summary>
[NoServerEffect("Keep-alive: the answer itself is the whole effect.")]
[Packet(PacketType.ClientFrontHeartbeat)]
public sealed class FrontHeartbeatHandler : PacketHandler<CLIENT_FRONT_HEARTBEAT>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_FRONT_HEARTBEAT req) =>
        ctx.SendAsync(new FRONT_CLIENT_HEARTBEAT());
}
