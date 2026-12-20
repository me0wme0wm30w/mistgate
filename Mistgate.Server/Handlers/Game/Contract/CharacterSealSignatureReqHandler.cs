using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_CHARACTER_SEAL_SIGNATURE_REQ -> GAME_CLIENT_CHARACTER_SEAL_SIGNATURE_REQ with a local (never broadcast)
/// transaction id.
/// </summary>
[Packet(PacketType.ClientGameCharacterSealSignatureReq)]
public sealed class CharacterSealSignatureReqHandler : PacketHandler<CLIENT_GAME_CHARACTER_SEAL_SIGNATURE_REQ>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_SEAL_SIGNATURE_REQ req)
    {
        await ctx.SendAsync(
            PacketType.GameClientCharacterSealSignatureReq,
            new GAME_CLIENT_CHARACTER_SEAL_SIGNATURE_REQ { TxTransaction = WalletService.TxHash() });
    }
}
