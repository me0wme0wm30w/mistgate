using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_TRANS_SERVER_AUTH (_packet_c_auth): first packet on the visited world's Gateway after an expedition /
/// Domination start (trans server type 1 / 3) -> GAME_CLIENT_AUTH; the client then sends TRANS_SERVER_SELECT_CHARACTER.
/// </summary>
[Packet(PacketType.ClientGameTransServerAuth)]
[BeforeAuth]
public sealed class TransServerAuthHandler(TransitAuthService transits)
    : PacketHandler<_packet_c_auth>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_auth req)
    {
        var result = await transits.AuthenticateAsync(ctx, (long)req.AccountUid, req.AuthKey, isReturn: false);

        await ctx.SendAsync(PacketType.GameClientAuth, new _packet_s_auth { Result = result });
    }
}
