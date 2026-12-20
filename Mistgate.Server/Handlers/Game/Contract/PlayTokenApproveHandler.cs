using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_PLAY_TOKEN_APPROVE (no reply): no token contracts; logged only.</summary>
[Packet(PacketType.ClientGamePlayTokenApprove)]
public sealed class PlayTokenApproveHandler : PacketHandler<CLIENT_GAME_PLAY_TOKEN_APPROVE>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_PLAY_TOKEN_APPROVE req)
    {
        ctx.Log.LogInformation(
            "wallet: play token approve ignored (no blockchain on this server) for {Owner}",
            WalletService.Owner(ctx.Session.CharacterId, ctx.Session.AccountId));

        return Task.CompletedTask;
    }
}
