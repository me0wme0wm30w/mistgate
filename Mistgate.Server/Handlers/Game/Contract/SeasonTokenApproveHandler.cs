using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_SEASON_TOKEN_APPROVE -> GAME_CLIENT_SEASON_TOKEN_APPROVE refused (no chain).</summary>
[Packet(PacketType.ClientGameSeasonTokenApprove)]
public sealed class SeasonTokenApproveHandler : PacketHandler<CLIENT_GAME_SEASON_TOKEN_APPROVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEASON_TOKEN_APPROVE req)
    {
        await ctx.SendAsync(PacketType.GameClientSeasonTokenApprove, new GAME_CLIENT_SEASON_TOKEN_APPROVE
        {
            Result = WalletService.Disabled,
            TransactionState = 0,
            TokenType = req.TokenType,
        });
    }
}
