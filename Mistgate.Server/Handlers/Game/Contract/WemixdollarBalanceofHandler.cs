using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_WEMIXDOLLAR_BALANCEOF -> GAME_CLIENT_WEMIXDOLLAR_BALANCEOF: the wallet's WEMIX$ balance, read from the
/// chain by the official server. No chain here: 0.
/// </summary>
[NoServerEffect("on-chain WEMIX$ balance read; the server keeps no WEMIX$ state")]
[Packet(PacketType.ClientGameWemixdollarBalanceof)]
public sealed class WemixdollarBalanceofHandler : PacketHandler<CLIENT_GAME_WEMIXDOLLAR_BALANCEOF>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WEMIXDOLLAR_BALANCEOF req)
    {
        await ctx.SendAsync(PacketType.GameClientWemixdollarBalanceof, new GAME_CLIENT_WEMIXDOLLAR_BALANCEOF
        {
            Balanceof = 0,
            BalanceofOrg = "0",
        });
    }
}
