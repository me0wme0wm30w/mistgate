using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_SEASON_TOKEN_EXCHANGE_ITEM -> GAME_CLIENT_SEASON_TOKEN_EXCHANGE_ITEM refused (no chain).
/// </summary>
[Packet(PacketType.ClientGameSeasonTokenExchangeItem)]
public sealed class SeasonTokenExchangeItemHandler : PacketHandler<CLIENT_GAME_SEASON_TOKEN_EXCHANGE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEASON_TOKEN_EXCHANGE_ITEM req)
    {
        await ctx.SendAsync(PacketType.GameClientSeasonTokenExchangeItem, new GAME_CLIENT_SEASON_TOKEN_EXCHANGE_ITEM
        {
            Result = WalletService.Disabled,
            TransactionState = 0,
        });
    }
}
