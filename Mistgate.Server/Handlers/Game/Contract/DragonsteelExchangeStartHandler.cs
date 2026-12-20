using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_DRAGONSTEEL_EXCHANGE_START -> GAME_CLIENT_DRAGONSTEEL_EXCHANGE_START refused (no chain).
/// </summary>
[Packet(PacketType.ClientGameDragonsteelExchangeStart)]
public sealed class DragonsteelExchangeStartHandler : PacketHandler<CLIENT_GAME_DRAGONSTEEL_EXCHANGE_START>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DRAGONSTEEL_EXCHANGE_START req)
    {
        await ctx.SendAsync(PacketType.GameClientDragonsteelExchangeStart, new GAME_CLIENT_DRAGONSTEEL_EXCHANGE_START
        {
            Result = WalletService.Disabled,
            PayId = "",
            GameResult = WalletService.Disabled,
            SignId = 0,
            SignAmount = req.Amount,
        });
    }
}
