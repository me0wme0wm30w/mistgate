using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_CHECK_WEMIXDOLLAR_APPROVE -> GAME_CLIENT_CHECK_WEMIXDOLLAR_APPROVE: no chain, reported as not approved.
/// </summary>
[Packet(PacketType.ClientGameCheckWemixdollarApprove)]
public sealed class CheckWemixdollarApproveHandler : PacketHandler<CLIENT_GAME_CHECK_WEMIXDOLLAR_APPROVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHECK_WEMIXDOLLAR_APPROVE req)
    {
        await ctx.SendAsync(PacketType.GameClientCheckWemixdollarApprove, new GAME_CLIENT_CHECK_WEMIXDOLLAR_APPROVE
        {
            Result = WalletService.Disabled,
            TxHash = "",
        });
    }
}
