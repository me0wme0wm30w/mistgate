using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>CLIENT_GAME_GET_HYDRA_REFINE_FEE (no reply): no HYDRA refining; logged only.</summary>
[Packet(PacketType.ClientGameGetHydraRefineFee)]
public sealed class GetHydraRefineFeeHandler : PacketHandler<CLIENT_GAME_GET_HYDRA_REFINE_FEE>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_HYDRA_REFINE_FEE req)
    {
        ctx.Log.LogInformation(
            "wallet: hydra refine fee ignored (no blockchain on this server) for {Owner}",
            WalletService.Owner(ctx.Session.CharacterId, ctx.Session.AccountId));

        return Task.CompletedTask;
    }
}
