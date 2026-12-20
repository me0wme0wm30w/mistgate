using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_HYDRA_APPROVE -> GAME_CLIENT_HYDRA_APPROVE refused (no chain).</summary>
[Packet(PacketType.ClientGameHydraApprove)]
public sealed class HydraApproveHandler : PacketHandler<CLIENT_GAME_HYDRA_APPROVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HYDRA_APPROVE req)
    {
        await ctx.SendAsync(
            PacketType.GameClientHydraApprove,
            new GAME_CLIENT_HYDRA_APPROVE { Result = WalletService.Disabled });
    }
}
