using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby.Contract;

/// <summary>CLIENT_LOBBY_NFT_NONCE -> LOBBY_CLIENT_NFT_NONCE with a fresh local nonce.</summary>
[Packet(PacketType.ClientLobbyNftNonce)]
public sealed class NftNonceHandler : PacketHandler<CLIENT_LOBBY_NFT_NONCE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_NFT_NONCE req)
    {
        await ctx.SendAsync(PacketType.LobbyClientNftNonce, new LOBBY_CLIENT_NFT_NONCE { Nonce = WalletService.Nonce() });
    }
}
