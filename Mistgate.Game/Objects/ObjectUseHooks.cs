using Microsoft.Extensions.DependencyInjection;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Quests;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Objects;

/// <summary>
/// What content says about a world object being used: an extra check before the cast starts (a guild coop boss summon
/// object needs a summon the guild can use, a Dead Valley stat bead a stat buff below its highest level), and what follows a finished use (quest and mission gathers, Dead Valley
/// stat beads, the Vigor refill, coop boss summons).
/// </summary>
public static class ObjectUseHooks
{
    /// <summary>Why the player may not start using the object; null when nothing objects.</summary>
    public static async Task<PacketError?> CheckAsync(IServiceProvider services, PlayerEntity player, Zone zone, WorldObject target)
    {
        // A stat bead whose stat buff is already at its highest level cannot be absorbed.
        if (await services.GetRequiredService<DeadValleyBeadRegistry>().RefuseMaxedAsync(player, target.ObjectId))
        {
            return PacketError.CastingUnableActionState;
        }

        var coopBosses = services.GetRequiredService<GuildCoopBossService>();

        return coopBosses.IsSummonObject(target.ObjectId)
            ? await coopBosses.CheckSummonAsync(player, zone, target.ObjectId)
            : null;
    }

    /// <summary>A use of the object finished and its rewards are out.</summary>
    public static async Task AfterUseAsync(PacketContext ctx, PlayerEntity player, Zone zone, WorldObject used)
    {
        var services = ctx.Services;
        var characterId = player.CharacterId;

        await services.GetRequiredService<QuestService>()
            .OnObjectGatheredAsync(ctx, characterId, used.ObjectId, used.Def.GatherType);

        // A stat bead absorbed in the Dead Valley scores.
        await services.GetRequiredService<DeadValleyBattleRegistry>().OnObjectUsedAsync(player, used.ObjectId);

        // Every gather refills Vigor (the exp booster) by EnergyTime_GatherCharge, capped per day.
        await services.GetRequiredService<ExpBoosterRegistry>().ChargeFromGatherAsync(characterId);

        var coopBosses = services.GetRequiredService<GuildCoopBossService>();
        if (coopBosses.IsSummonObject(used.ObjectId))
        {
            await coopBosses.SummonAsync(player, zone, used.ObjectId);
        }
    }
}
