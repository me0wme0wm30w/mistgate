using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_WEMIX_NONCE -> GAME_CLIENT_WEMIX_NONCE with a fresh local nonce.</summary>
[Packet(PacketType.ClientGameWemixNonce)]
public sealed class WemixNonceHandler : PacketHandler<CLIENT_GAME_WEMIX_NONCE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WEMIX_NONCE req)
    {
        await ctx.SendAsync(
            PacketType.GameClientWemixNonce,
            new GAME_CLIENT_WEMIX_NONCE { Nonce = WalletService.Nonce() });
    }
}
