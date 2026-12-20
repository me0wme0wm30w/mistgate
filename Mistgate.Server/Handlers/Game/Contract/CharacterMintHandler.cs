using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_CHARACTER_MINT (no reply): NFT minting is disabled on this server; logged only.</summary>
[Packet(PacketType.ClientGameCharacterMint)]
public sealed class CharacterMintHandler : PacketHandler<CLIENT_GAME_CHARACTER_MINT>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_MINT req)
    {
        ctx.Log.LogInformation(
            "wallet: character mint ignored (no blockchain on this server) for {Owner}",
            WalletService.Owner(ctx.Session.CharacterId, ctx.Session.AccountId));

        return Task.CompletedTask;
    }
}
