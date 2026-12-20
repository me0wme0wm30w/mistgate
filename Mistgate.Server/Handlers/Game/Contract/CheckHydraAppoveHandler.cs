using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_CHECK_HYDRA_APPOVE -> GAME_CLIENT_CHECK_HYDRA_APPOVE: no chain, reported as not approved.
/// </summary>
[Packet(PacketType.ClientGameCheckHydraAppove)]
public sealed class CheckHydraAppoveHandler : PacketHandler<CLIENT_GAME_CHECK_HYDRA_APPOVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHECK_HYDRA_APPOVE req)
    {
        await ctx.SendAsync(PacketType.GameClientCheckHydraAppove, new GAME_CLIENT_CHECK_HYDRA_APPOVE
        {
            Result = WalletService.Disabled,
            TxHash = "",
        });
    }
}
