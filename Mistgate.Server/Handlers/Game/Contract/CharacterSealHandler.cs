using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_CHARACTER_SEAL (no reply): NFT sealing is disabled on this server; logged only.</summary>
[Packet(PacketType.ClientGameCharacterSeal)]
public sealed class CharacterSealHandler : PacketHandler<CLIENT_GAME_CHARACTER_SEAL>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_SEAL req)
    {
        ctx.Log.LogInformation(
            "wallet: character seal ignored (no blockchain on this server) for {Owner}",
            WalletService.Owner(ctx.Session.CharacterId, ctx.Session.AccountId));

        return Task.CompletedTask;
    }
}
