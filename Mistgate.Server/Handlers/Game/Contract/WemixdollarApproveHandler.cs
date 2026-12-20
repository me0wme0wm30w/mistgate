using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_WEMIXDOLLAR_APPROVE -> GAME_CLIENT_WEMIXDOLLAR_APPROVE refused (no chain).</summary>
[Packet(PacketType.ClientGameWemixdollarApprove)]
public sealed class WemixdollarApproveHandler : PacketHandler<CLIENT_GAME_WEMIXDOLLAR_APPROVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WEMIXDOLLAR_APPROVE req)
    {
        await ctx.SendAsync(
            PacketType.GameClientWemixdollarApprove,
            new GAME_CLIENT_WEMIXDOLLAR_APPROVE { Result = WalletService.Disabled });
    }
}
