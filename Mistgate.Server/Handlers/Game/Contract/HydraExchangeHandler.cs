using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_HYDRA_EXCHANGE (no own reply) -> GAME_CLIENT_HYDRA_EXCHANGE_RESULT refused: token exchange is disabled.
/// </summary>
[Packet(PacketType.ClientGameHydraExchange)]
public sealed class HydraExchangeHandler : PacketHandler<CLIENT_GAME_HYDRA_EXCHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HYDRA_EXCHANGE req)
    {
        await ctx.SendAsync(PacketType.GameClientHydraExchangeResult, new GAME_CLIENT_HYDRA_EXCHANGE_RESULT
        {
            ExchangeType = req.ExchangeType,
            TransactionState = 0,
            Result = WalletService.Disabled,
            TxResult = "",
        });
    }
}
