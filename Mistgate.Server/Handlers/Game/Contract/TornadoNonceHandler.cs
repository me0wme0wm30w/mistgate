using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_TORNADO_NONCE -> GAME_CLIENT_TORNADO_NONCE with a fresh local nonce.</summary>
[Packet(PacketType.ClientGameTornadoNonce)]
public sealed class TornadoNonceHandler : PacketHandler<CLIENT_GAME_TORNADO_NONCE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_TORNADO_NONCE req)
    {
        await ctx.SendAsync(PacketType.GameClientTornadoNonce, new GAME_CLIENT_TORNADO_NONCE
        {
            Nonce = WalletService.Nonce(),
            ContractType = req.ContractType,
        });
    }
}
