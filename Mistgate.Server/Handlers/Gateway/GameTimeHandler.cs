using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Gateway;

/// <summary>CLIENT_GAME_TIME -> GAME_CLIENT_TIME (server clock).</summary>
[NoServerEffect("Clock sync: answers the server time, no state.")]
[Packet(PacketType.ClientGameTime)]
[BeforeAuth]
public sealed class GameTimeHandler : PacketHandler<_packet_c_time>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_time req)
    {
        var now = DateTimeOffset.UtcNow;

        return ctx.SendAsync(PacketType.GameClientTime, new _packet_s_time
        {
            Time = (int)now.ToUnixTimeSeconds(),
            TimeMs = now.ToUnixTimeMilliseconds(),
        });
    }
}
