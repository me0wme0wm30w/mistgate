using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_CHARACTER_MINT_SIGNATURE_REQ -> GAME_CLIENT_CHARACTER_MINT_SIGNATURE_REQ with a local (never broadcast)
/// transaction id.
/// </summary>
[Packet(PacketType.ClientGameCharacterMintSignatureReq)]
public sealed class CharacterMintSignatureReqHandler : PacketHandler<CLIENT_GAME_CHARACTER_MINT_SIGNATURE_REQ>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_MINT_SIGNATURE_REQ req)
    {
        await ctx.SendAsync(
            PacketType.GameClientCharacterMintSignatureReq,
            new GAME_CLIENT_CHARACTER_MINT_SIGNATURE_REQ { TxTransaction = WalletService.TxHash() });
    }
}
