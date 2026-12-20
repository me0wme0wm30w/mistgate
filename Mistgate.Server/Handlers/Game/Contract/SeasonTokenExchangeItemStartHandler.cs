using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_SEASON_TOKEN_EXCHANGE_ITEM_START -> GAME_CLIENT_SEASON_TOKEN_EXCHANGE_ITEM_START refused (no chain).
/// </summary>
[Packet(PacketType.ClientGameSeasonTokenExchangeItemStart)]
public sealed class SeasonTokenExchangeItemStartHandler : PacketHandler<CLIENT_GAME_SEASON_TOKEN_EXCHANGE_ITEM_START>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEASON_TOKEN_EXCHANGE_ITEM_START req)
    {
        var reply = new GAME_CLIENT_SEASON_TOKEN_EXCHANGE_ITEM_START
        {
            Result = WalletService.Disabled,
            TxTransaction = "",
            ExchangeItemIdx = req.ExchangeItemIdx,
            ExchangeItemIdxCount = req.ExchangeItemIdxCount,
            WantGas = "0",
            TransactionState = 0,
        };

        await ctx.SendAsync(PacketType.GameClientSeasonTokenExchangeItemStart, reply);
    }
}
