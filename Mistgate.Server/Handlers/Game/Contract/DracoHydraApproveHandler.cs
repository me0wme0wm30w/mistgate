using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_DRACO_HYDRA_APPROVE -> GAME_CLIENT_DRACO_HYDRA_APPROVE refused (no chain).</summary>
[Packet(PacketType.ClientGameDracoHydraApprove)]
public sealed class DracoHydraApproveHandler : PacketHandler<CLIENT_GAME_DRACO_HYDRA_APPROVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DRACO_HYDRA_APPROVE req)
    {
        await ctx.SendAsync(
            PacketType.GameClientDracoHydraApprove,
            new GAME_CLIENT_DRACO_HYDRA_APPROVE { Result = WalletService.Disabled });
    }
}
