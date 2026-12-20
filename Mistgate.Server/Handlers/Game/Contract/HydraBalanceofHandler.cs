using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_HYDRA_BALANCEOF -> GAME_CLIENT_HYDRA_BALANCEOF: the wallet's HYDRA balance and refine fees, read from
/// the chain by the official server. No chain here: balance and fees 0.
/// </summary>
[NoServerEffect("on-chain HYDRA balance read; the server keeps no HYDRA state")]
[Packet(PacketType.ClientGameHydraBalanceof)]
public sealed class HydraBalanceofHandler : PacketHandler<CLIENT_GAME_HYDRA_BALANCEOF>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HYDRA_BALANCEOF req)
    {
        await ctx.SendAsync(PacketType.GameClientHydraBalanceof, new GAME_CLIENT_HYDRA_BALANCEOF
        {
            Balanceof = 0,
            DracoFee = 0,
            SeptariaFee = 0,
            DarksteelFee = 0,
            FeeStage = 0,
            DracoAdd = 0,
            BalanceofOrg = "0",
        });
    }
}
