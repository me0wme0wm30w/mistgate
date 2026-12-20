using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_SEASON_TOKEN_EXCHANGE_START -> GAME_CLIENT_SEASON_TOKEN_EXCHANGE_START refused (no chain).
/// </summary>
[Packet(PacketType.ClientGameSeasonTokenExchangeStart)]
public sealed class SeasonTokenExchangeStartHandler : PacketHandler<CLIENT_GAME_SEASON_TOKEN_EXCHANGE_START>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEASON_TOKEN_EXCHANGE_START req)
    {
        await ctx.SendAsync(PacketType.GameClientSeasonTokenExchangeStart, new GAME_CLIENT_SEASON_TOKEN_EXCHANGE_START
        {
            Result = WalletService.Disabled,
            TxTransaction = "",
            Amount = req.Amount,
            WantGas = "0",
            TransactionState = 0,
            MakeTokenType = (int)req.MakeTokenType,
        });
    }
}
