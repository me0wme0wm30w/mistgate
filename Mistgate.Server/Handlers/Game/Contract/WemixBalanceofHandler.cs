using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_WEMIX_BALANCEOF -> GAME_CLIENT_WEMIX_BALANCEOF: the wallet's WEMIX balance, read from the chain by the
/// official server. No chain here: 0.
/// </summary>
[NoServerEffect("on-chain WEMIX balance read; the server keeps no WEMIX state")]
[Packet(PacketType.ClientGameWemixBalanceof)]
public sealed class WemixBalanceofHandler : PacketHandler<CLIENT_GAME_WEMIX_BALANCEOF>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WEMIX_BALANCEOF req)
    {
        await ctx.SendAsync(PacketType.GameClientWemixBalanceof, new GAME_CLIENT_WEMIX_BALANCEOF
        {
            Balanceof = 0,
            BalanceofOrg = "0",
        });
    }
}
