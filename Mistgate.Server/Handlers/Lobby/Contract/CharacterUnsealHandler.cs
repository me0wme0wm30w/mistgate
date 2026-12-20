using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby.Contract;

/// <summary>CLIENT_LOBBY_CHARACTER_UNSEAL (no reply): NFT unsealing is disabled on this server; logged only.</summary>
[Packet(PacketType.ClientLobbyCharacterUnseal)]
public sealed class CharacterUnsealHandler : PacketHandler<CLIENT_LOBBY_CHARACTER_UNSEAL>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_CHARACTER_UNSEAL req)
    {
        var owner = WalletService.Owner(ctx.Session.CharacterId, ctx.Session.AccountId);
        ctx.Log.LogInformation("wallet: character unseal ignored (no blockchain on this server) for {Owner}", owner);

        return Task.CompletedTask;
    }
}
