using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Gateway;

/// <summary>CLIENT_GAME_HEARTBEAT -> GAME_CLIENT_HEARTBEAT. Unanswered heartbeats drop the connection.</summary>
[NoServerEffect("Keep-alive: the answer itself is the whole effect.")]
[Packet(PacketType.ClientGameHeartbeat)]
[BeforeAuth]
public sealed class GameHeartbeatHandler : PacketHandler<_packet_c_heartbeat>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_heartbeat req) =>
        ctx.SendAsync(PacketType.GameClientHeartbeat, new _packet_s_heartbeat());
}
