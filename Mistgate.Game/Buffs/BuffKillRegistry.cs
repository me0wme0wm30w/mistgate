using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat.Kills;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Instances;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Buffs;

/// <summary>
/// A monster died to a buff (DoT / buff attack) or to the damage a player reflected: rewards for the buff owner (the
/// reflecting player) and the instance clear check.
/// </summary>
public sealed class BuffKillRegistry(
    BuffStateRegistry state,
    WorldService world,
    IServiceScopeFactory scopes,
    ILogger<BuffKillRegistry> log)
{
    /// <summary>A monster died to a buff (DoT / buff attack): rewards for the owner, instance clear check.</summary>
    public async Task KilledAsync(Zone zone, MonsterEntity monster, long ownerCid)
    {
        state.Remove(BuffRegistry.Monster(monster.Uid));

        try
        {
            await using var scope = scopes.CreateAsyncScope();

            if (ownerCid != 0 && world.Find(ownerCid) is { } killer)
            {
                // Rewards run as if the killer had sent a packet: an empty frame carries its session.
                var emptyFrame = new PacketFrame(0, 0, 0, 0, 0, ReadOnlyMemory<byte>.Empty);
                var context = new PacketContext(killer.Session, emptyFrame, scope.ServiceProvider, log);
                var rewards = scope.ServiceProvider.GetRequiredService<KillRewardService>();

                await rewards.RewardKillAsync(context, killer, zone, monster);
            }

            var instanceClear = scope.ServiceProvider.GetRequiredService<InstanceClearService>();
            await instanceClear.OnMonsterKilledAsync(zone, monster);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "buffs: kill handling of {Uid} failed", monster.Uid);
        }
    }
}
