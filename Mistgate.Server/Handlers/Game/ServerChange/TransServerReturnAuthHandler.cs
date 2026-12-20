using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_TRANS_SERVER_RETURN_AUTH (_packet_c_auth): first packet on the home Gateway after
/// WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD (trans server type 2) -> GAME_CLIENT_AUTH; the client then sends
/// TRANS_SERVER_RETURN_SELECT_CHARACTER.
/// </summary>
[Packet(PacketType.ClientGameTransServerReturnAuth)]
[BeforeAuth]
public sealed class TransServerReturnAuthHandler(TransitAuthService transits)
    : PacketHandler<_packet_c_auth>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_auth req)
    {
        var result = await transits.AuthenticateAsync(ctx, (long)req.AccountUid, req.AuthKey, isReturn: true);

        await ctx.SendAsync(PacketType.GameClientAuth, new _packet_s_auth { Result = result });
    }
}
