using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Gateway;

/// <summary>CLIENT_GATEWAY_HEARTBEAT -> GATEWAY_CLIENT_HEARTBEAT.</summary>
[NoServerEffect("Keep-alive: the answer itself is the whole effect.")]
[Packet(PacketType.ClientGatewayHeartbeat)]
[BeforeAuth]
public sealed class GatewayHeartbeatHandler : PacketHandler<CLIENT_GATEWAY_HEARTBEAT>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GATEWAY_HEARTBEAT req) =>
        ctx.SendAsync(new GATEWAY_CLIENT_HEARTBEAT { ServerTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
}
