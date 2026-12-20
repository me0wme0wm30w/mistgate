using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat;
using Mistgate.Game.Stats;
using Mistgate.Game.World;

namespace Mistgate.Game.Buffs;

/// <summary>
/// One step of the 250 ms buff loop (run by <see cref="BuffClockRegistry"/>): expiry (GAME_CLIENT_DETACH_BUFF), periodic (BuffType 2) ticks, crowd-control
/// clean-up, stat refreshes of characters whose buffs changed and saving of changed logout-surviving buffs.
/// </summary>
public sealed class BuffTickRegistry(
    BuffStateRegistry state,
    WorldService world,
    BuffEffectRegistry effects,
    BuffBroadcastRegistry broadcast,
    BuffPersistenceRegistry persistence,
    PlayerCombatProfileRegistry profiles,
    IServiceScopeFactory scopes,
    ILogger<BuffTickRegistry> log)
{
    /// <summary>Grace after the end time in which a periodic buff still gets its last tick.</summary>
    private const int LastTickGraceMs = 100;

    /// <summary>One loop step over every buff holder.</summary>
    public async Task TickAsync()
    {
        var now = DateTime.UtcNow;

        foreach (var (key, holder) in state.Snapshot())
        {
            await TickHolderAsync(key, holder, now);
        }

        state.PruneDisabled();
        await RefreshStatsAsync();

        foreach (var characterId in state.PersistDirty())
        {
            await persistence.PersistAsync(characterId);
        }
    }

    private async Task TickHolderAsync(AoiKey key, BuffHolder holder, DateTime now)
    {
        if (key.EntityType == EntityTypes.User)
        {
            // Offline, between zones or dead: the buffs stay frozen.
            if (world.Find((long)key.Uid) is not { Hp: > 0 })
            {
                return;
            }
        }
        else if (world.FindZone(holder.ZoneUid)?.Monsters.GetValueOrDefault(key.Uid) is not { Dead: false })
        {
            state.Remove(key);

            return;
        }

        List<ActiveBuff> ticks = [];
        List<ActiveBuff> expired = [];
        lock (holder)
        {
            foreach (var buff in holder.Buffs.Values)
            {
                if (IsTickDue(buff, now))
                {
                    ticks.Add(buff);
                    buff.NextTickAt += BuffRegistry.PeriodicInterval;
                }

                if (!buff.Infinite && buff.EndsAt <= now)
                {
                    expired.Add(buff);
                }
            }

            foreach (var buff in expired)
            {
                holder.Buffs.Remove(buff.Id);
            }
        }

        foreach (var buff in ticks)
        {
            await effects.ApplyAsync(key, holder, buff);
        }

        foreach (var buff in expired)
        {
            await broadcast.SendDetachAsync(key, holder, buff.Id);
            state.MarkChanged(key, buff);
        }
    }

    private static bool IsTickDue(ActiveBuff buff, DateTime now)
    {
        if (buff.Def.Kind != BuffKind.Periodic || buff.NextTickAt > now)
        {
            return false;
        }

        return buff.Infinite || buff.NextTickAt <= buff.EndsAt!.Value.AddMilliseconds(LastTickGraceMs);
    }

    /// <summary>
    /// Recompute and push the stats of online characters whose buffs changed (also the monster-side combat profile).
    /// </summary>
    private async Task RefreshStatsAsync()
    {
        foreach (var characterId in state.StatsDirty())
        {
            state.ClearStatsDirty(characterId);
            if (world.Find(characterId) is null)
            {
                continue;
            }

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var statsService = scope.ServiceProvider.GetRequiredService<CharacterStatsService>();
                var stats = await statsService.PushAsync(null, characterId);

                if (stats is not null)
                {
                    profiles.SetProfile(characterId, stats);
                }
            }
            catch (Exception exception)
            {
                log.LogDebug(exception, "buffs: stat refresh of {Cid} failed", characterId);
            }
        }
    }
}
