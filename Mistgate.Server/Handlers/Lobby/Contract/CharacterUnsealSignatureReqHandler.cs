using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby.Contract;

/// <summary>
/// CLIENT_LOBBY_CHARACTER_UNSEAL_SIGNATURE_REQ (no own reply) -> LOBBY_GAME_CHARACTER_UNSEAL_SIGNATURE_REQ with a local
/// transaction id.
/// </summary>
[Packet(PacketType.ClientLobbyCharacterUnsealSignatureReq)]
public sealed class CharacterUnsealSignatureReqHandler : PacketHandler<CLIENT_LOBBY_CHARACTER_UNSEAL_SIGNATURE_REQ>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_CHARACTER_UNSEAL_SIGNATURE_REQ req)
    {
        await ctx.SendAsync(PacketType.LobbyGameCharacterUnsealSignatureReq, new LOBBY_GAME_CHARACTER_UNSEAL_SIGNATURE_REQ
        {
            TxTransaction = WalletService.TxHash(),
            TokenId = req.TokenId,
        });
    }
}
