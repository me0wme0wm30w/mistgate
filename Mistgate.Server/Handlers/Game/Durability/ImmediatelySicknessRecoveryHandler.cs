using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Durability;

/// <summary>
/// CLIENT_GAME_IMMEDIATELY_SICKNESS_RECOVERY {recovery_type}: clear the sickness stacks at once. There is no price
/// table in this build, so recovery is free -> GAME_CLIENT_IMMEDIATELY_SICKNESS_RECOVERY.
/// </summary>
[Packet(PacketType.ClientGameImmediatelySicknessRecovery)]
public sealed class ImmediatelySicknessRecoveryHandler(GrowthService growth)
    : PacketHandler<CLIENT_GAME_IMMEDIATELY_SICKNESS_RECOVERY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_IMMEDIATELY_SICKNESS_RECOVERY req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var sickness = await growth.GetAsync(characterId, GrowthKind.Sickness, 0);
        sickness.Exp = 0;
        await growth.SaveAsync();

        await ctx.SendAsync(
            PacketType.GameClientImmediatelySicknessRecovery,
            new GAME_CLIENT_IMMEDIATELY_SICKNESS_RECOVERY { Result = 0 });
    }
}
