using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_NFT_TOKEN_INFO_CHECK -> GAME_CLIENT_NFT_TOKEN_INFO_CHECK: the character's NFT token id. Characters are
/// never minted here (CHARACTER_MINT is not executed), so there is no token: id 0, not mainnet.
/// </summary>
[NoServerEffect("NFT token lookup on chain; characters are never minted on this server")]
[Packet(PacketType.ClientGameNftTokenInfoCheck)]
public sealed class NftTokenInfoCheckHandler : PacketHandler<CLIENT_GAME_NFT_TOKEN_INFO_CHECK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_NFT_TOKEN_INFO_CHECK req)
    {
        await ctx.SendAsync(PacketType.GameClientNftTokenInfoCheck, new GAME_CLIENT_NFT_TOKEN_INFO_CHECK
        {
            TokenId = 0,
            IsMainnetToken = false,
        });
    }
}
