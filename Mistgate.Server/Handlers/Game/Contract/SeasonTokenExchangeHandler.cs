using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_SEASON_TOKEN_EXCHANGE -> GAME_CLIENT_SEASON_TOKEN_EXCHANGE refused (no chain).</summary>
[Packet(PacketType.ClientGameSeasonTokenExchange)]
public sealed class SeasonTokenExchangeHandler : PacketHandler<CLIENT_GAME_SEASON_TOKEN_EXCHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEASON_TOKEN_EXCHANGE req)
    {
        await ctx.SendAsync(PacketType.GameClientSeasonTokenExchange, new GAME_CLIENT_SEASON_TOKEN_EXCHANGE
        {
            Result = WalletService.Disabled,
            TransactionState = 0,
            TokenType = req.TokenType,
        });
    }
}
