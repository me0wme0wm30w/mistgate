using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Durability;

/// <summary>
/// CLIENT_GAME_SICKNESS_RECOVERY_SUPPORT_REGISTER: ask for recovery support (once until recovered) ->
/// GAME_CLIENT_SICKNESS_RECOVERY_SUPPORT_REGISTER.
/// </summary>
[Packet(PacketType.ClientGameSicknessRecoverySupportRegister)]
public sealed class SicknessRecoverySupportRegisterHandler(GrowthService growth)
    : PacketHandler<CLIENT_GAME_SICKNESS_RECOVERY_SUPPORT_REGISTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SICKNESS_RECOVERY_SUPPORT_REGISTER req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var sickness = await growth.GetAsync(characterId, GrowthKind.Sickness, 0);
        int result = sickness.Level > 0 ? ItemOpsService.ErrState : ItemOpsService.Ok;
        sickness.Level = 1;
        await growth.SaveAsync();

        await ctx.SendAsync(
            PacketType.GameClientSicknessRecoverySupportRegister,
            new GAME_CLIENT_SICKNESS_RECOVERY_SUPPORT_REGISTER { Result = result });
    }
}
