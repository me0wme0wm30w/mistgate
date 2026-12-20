using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_CHECK_DRACO_APPOVE -> GAME_CLIENT_CHECK_DRACO_APPOVE: no chain, reported as not approved (empty tx).
/// </summary>
[Packet(PacketType.ClientGameCheckDracoAppove)]
public sealed class CheckDracoAppoveHandler : PacketHandler<CLIENT_GAME_CHECK_DRACO_APPOVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHECK_DRACO_APPOVE req)
    {
        await ctx.SendAsync(PacketType.GameClientCheckDracoAppove, new GAME_CLIENT_CHECK_DRACO_APPOVE
        {
            Result = WalletService.Disabled,
            TxHash = "",
        });
    }
}
