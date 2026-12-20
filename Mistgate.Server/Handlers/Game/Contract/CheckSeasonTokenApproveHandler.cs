using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_CHECK_SEASON_TOKEN_APPROVE -> GAME_CLIENT_CHECK_SEASON_TOKEN_APPROVE: no chain, reported as not
/// approved.
/// </summary>
[Packet(PacketType.ClientGameCheckSeasonTokenApprove)]
public sealed class CheckSeasonTokenApproveHandler : PacketHandler<CLIENT_GAME_CHECK_SEASON_TOKEN_APPROVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHECK_SEASON_TOKEN_APPROVE req)
    {
        await ctx.SendAsync(PacketType.GameClientCheckSeasonTokenApprove, new GAME_CLIENT_CHECK_SEASON_TOKEN_APPROVE
        {
            Result = WalletService.Disabled,
            WantGas = "0",
            TxTransaction = "",
            TransactionState = 0,
            TokenType = req.TokenType,
        });
    }
}
