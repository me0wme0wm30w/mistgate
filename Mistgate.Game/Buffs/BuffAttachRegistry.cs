using Mistgate.Config;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Buffs;

/// <summary>
/// Attaching a buff (<see cref="BuffAttachRules"/>): the debuff probability roll with the BuffArmorType stats, the blocking
/// states, UpdateRule / BuffOverlap (stack, refresh, replace, ignore), detachBuffID, dispel / cleanse states and the
/// BUFF_OVERLAPCALL stack-threshold buffs (new buffs and new stacks only). GAME_CLIENT_ATTACH_BUFF goes to the entity and
/// everyone who sees it, except for refused / ignored applications. Instant buffs apply their effects at once.
/// </summary>
public sealed class BuffAttachRegistry(
    BuffDataRegistry defs,
    BuffStateRegistry state,
    WorldService world,
    BuffBroadcastRegistry broadcast,
    BuffEffectRegistry effects,
    BuffDetachRegistry detach,
    BuffClockRegistry clock,
    ServerConfig config)
{
    /// <summary>The debuff roll draws 0..1000 (per mille).</summary>
    private const int ProbabilityRollMax = 1001;

    private static readonly IReadOnlyDictionary<int, long> NoStats = new Dictionary<int, long>();

    /// <summary>
    /// Attach a buff. <paramref name="zoneUid"/> is needed for monsters (their zone); players are found in the world.
    /// <paramref name="roll"/> false skips the debuff probability roll (items, GM, scripted content).
    /// </summary>
    public async Task<BuffAttachResult> AttachAsync(
        AoiKey target,
        int buffId,
        int level = 1,
        BuffCaster? caster = null,
        long zoneUid = 0,
        bool roll = true)
    {
        if (defs.Def(buffId) is not { } buffDef)
        {
            return BuffAttachResult.Refused;
        }

        caster ??= BuffCaster.System;
        var casterStats = StatsOf(caster);

        if (roll && buffDef.IsDebuff && !RollDebuff(buffDef, caster, casterStats, target))
        {
            return BuffAttachResult.Refused;
        }

        level = Math.Max(1, level);
        var now = DateTime.UtcNow;
        var holder = state.Holder(target);
        TrackZone(holder, target, zoneUid);

        var bonusSeconds = BuffArmorRules.DurationBonusSeconds(buffDef, casterStats);
        var endAt = EndAt(buffDef, now, bonusSeconds);
        var removed = new List<ActiveBuff>();
        var result = BuffAttachRules.Put(holder, buffDef, level, caster, now, endAt, removed);
        if (!result.Applied)
        {
            return result;
        }

        var buff = result.Buff!;
        await AnnounceAsync(target, holder, buff, removed, now);

        if (buffDef.Kind == BuffKind.Instant)
        {
            await effects.ApplyAsync(target, holder, buff);
        }

        if (result.Grew)
        {
            await OverlapCallsAsync(target, buff, caster, zoneUid);
        }

        if (target.EntityType == EntityTypes.User)
        {
            MarkPlayerChanged((long)target.Uid, buffDef, removed);
        }

        clock.StartLoop();

        return result;
    }

    /// <summary>End time of the buff at a given level, attached now.</summary>
    private Func<int, DateTime?> EndAt(BuffDef buffDef, DateTime now, float bonusSeconds)
    {
        return buffLevel => BuffAttachRules.EndOf(
            buffDef,
            buffLevel,
            now,
            bonusSeconds,
            config.DailyResetHourUtc,
            config.BuffAlignRounding);
    }

    private bool RollDebuff(
        BuffDef buffDef,
        BuffCaster caster,
        IReadOnlyDictionary<int, long> casterStats,
        AoiKey target)
    {
        var pvp = caster.Type == EntityTypes.User && target.EntityType == EntityTypes.User;
        var chance = BuffArmorRules.Chance(buffDef, casterStats, StatsOf(target), pvp);

        return BuffArmorRules.Hits(buffDef, chance, Random.Shared.Next(ProbabilityRollMax));
    }

    private void TrackZone(BuffHolder holder, AoiKey target, long zoneUid)
    {
        if (zoneUid != 0)
        {
            holder.ZoneUid = zoneUid;
        }
        else if (target.EntityType == EntityTypes.User && world.Find((long)target.Uid) is { } player)
        {
            holder.ZoneUid = player.ZoneUid;
        }
    }

    private async Task AnnounceAsync(
        AoiKey target,
        BuffHolder holder,
        ActiveBuff buff,
        List<ActiveBuff> removed,
        DateTime now)
    {
        foreach (var gone in removed)
        {
            await broadcast.SendDetachAsync(target, holder, gone.Id);
        }

        var attach = new _packet_s_attach_buff
        {
            Type = target.EntityType,
            Uid = target.Uid,
            AttachBuffInfo = BuffViewRegistry.View(buff, now),
        };
        await broadcast.SendAboutAsync(target, holder, PacketType.GameClientAttachBuff, attach);
    }

    private void MarkPlayerChanged(long characterId, BuffDef buffDef, List<ActiveBuff> removed)
    {
        if (buffDef.HasStats || removed.Any(gone => gone.Def.HasStats))
        {
            state.MarkStatsDirty(characterId);
        }

        if (buffDef.KeepOnLogout || removed.Any(gone => gone.Def.KeepOnLogout))
        {
            state.MarkPersistDirty(characterId);
        }
    }

    /// <summary>
    /// Current stats of an entity for the BuffArmorType rules: a player's last computed stats, else its buff modifiers.
    /// </summary>
    private IReadOnlyDictionary<int, long> StatsOf(AoiKey key)
    {
        if (key.EntityType == EntityTypes.User && state.LastStats((long)key.Uid) is { } stats)
        {
            return stats.All;
        }

        return state.StatsOf(key);
    }

    private IReadOnlyDictionary<int, long> StatsOf(BuffCaster caster)
    {
        return caster.Uid == 0 ? NoStats : StatsOf(new AoiKey(caster.Type, caster.Uid));
    }

    private async Task OverlapCallsAsync(AoiKey target, ActiveBuff buff, BuffCaster caster, long zoneUid)
    {
        if (buff.Def.OverlapCallGroup <= 0)
        {
            return;
        }

        foreach (var call in defs.OverlapCalls(buff.Def.OverlapCallGroup))
        {
            if (buff.Stacks < call.MinStacks || buff.Stacks > call.MaxStacks)
            {
                continue;
            }

            foreach (var detachId in call.Detach.Where(id => id > 0))
            {
                await detach.DetachAsync(target, detachId);
            }

            foreach (var attachId in call.Attach.Where(id => id > 0 && id != buff.Id))
            {
                if (!state.Has(target, attachId))
                {
                    await AttachAsync(target, attachId, buff.Level, caster, zoneUid, roll: false);
                }
            }
        }
    }
}
