using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_DRAGONSTEEL_EXCHANGE_VERIFY -> GAME_CLIENT_DRAGONSTEEL_EXCHANGE_VERIFY refused (no chain).
/// </summary>
[Packet(PacketType.ClientGameDragonsteelExchangeVerify)]
public sealed class DragonsteelExchangeVerifyHandler : PacketHandler<CLIENT_GAME_DRAGONSTEEL_EXCHANGE_VERIFY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DRAGONSTEEL_EXCHANGE_VERIFY req)
    {
        await ctx.SendAsync(PacketType.GameClientDragonsteelExchangeVerify, new GAME_CLIENT_DRAGONSTEEL_EXCHANGE_VERIFY
        {
            Result = WalletService.Disabled,
            DragonsteelAmount = 0,
            OrderId = req.PayId,
        });
    }
}
