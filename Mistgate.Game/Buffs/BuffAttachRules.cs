using Mistgate.Config;

namespace Mistgate.Game.Buffs;

/// <summary>
/// The attach decision of one buff on one holder, matching the game's buff rules. Pure: the caller holds no lock, sends
/// the packets and runs BUFF_OVERLAPCALL.
///  - blockers (any ApplyType): state 4032 whose value is this buff id; state 4043 whose value is one of this buff's
///    effect indices;
///    ApplyType 0: state 4036; ApplyType 1: state 4002 or 4003; ApplyType 2: nothing else;
///  - UpdateRule 1 + active: ignored;
///  - BuffOverlap &gt; 0: below max one more stack, the new level, the timer reset to the full duration and the attack
///    id updated;
///    at max only a finite buff's timer is reset (level, stacks and attack id kept), an infinite one is ignored;
///  - BuffOverlap 0: the same level resets a finite buff's timer and the attack id (an infinite one is ignored); another level
///    detaches the old buff and attaches a fresh one;
///  - a new buff runs detachBuffID; a new buff or a new stack runs its states: 4036 dispels ApplyType 0, 4002 cleanses
///    ApplyType 1 (ApplyType 2 is never touched), 4048 removes the buffs carrying state <c>value</c>.
/// </summary>
public static class BuffAttachRules
{
    private const int LastHourOfDay = 23;

    /// <summary>
    /// Attach under the holder lock; the buffs it removes (replaced, detachBuffID, dispel, cleanse) go to
    /// <paramref name="removed"/>.
    /// </summary>
    public static BuffAttachResult Put(
        BuffHolder holder,
        BuffDef buffDef,
        int level,
        BuffCaster caster,
        DateTime now,
        Func<int, DateTime?> endAt,
        List<ActiveBuff> removed)
    {
        lock (holder)
        {
            if (Blocked(holder.Buffs.Values, buffDef))
            {
                return BuffAttachResult.Refused;
            }

            var result = Update(holder, buffDef, level, caster, now, endAt, removed);

            if (result.Grew)
            {
                RunStates(holder, result.Buff!, result.Outcome != BuffAttachOutcome.Stacked, removed);
            }

            return result;
        }
    }

    /// <summary>True when an active buff refuses <paramref name="buffDef"/> (immunity, dispel and blocking states).</summary>
    public static bool Blocked(IEnumerable<ActiveBuff> active, BuffDef buffDef)
    {
        foreach (var buff in active)
        {
            if (buff.Def.HasStateValue(BuffEffectId.BlockBuff, buffDef.Id))
            {
                return true;
            }

            if (buffDef.Effects.Any(effect => buff.Def.HasStateValue(BuffEffectId.BlockEffect, effect.Index)))
            {
                return true;
            }

            if (buffDef.IsBuff && buff.Def.HasState(BuffEffectId.Dispel))
            {
                return true;
            }

            bool immune = buff.Def.HasState(BuffEffectId.ImmuneDebuff) || buff.Def.HasState(BuffEffectId.Invincible);
            if (buffDef.IsDebuff && immune)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Wall-clock end of a buff attached now (null = infinite): its duration plus the BuffArmorType bonus; BuffTimeAlignType 1
    /// snaps to the daily reset at <paramref name="resetHour"/> on or before (or after, per <paramref name="rounding"/>) the
    /// nominal end.
    /// </summary>
    public static DateTime? EndOf(
        BuffDef buffDef,
        int level,
        DateTime now,
        float bonusSeconds,
        int resetHour,
        BuffAlignRounding rounding)
    {
        var duration = buffDef.DurationAt(level);
        if (duration <= 0)
        {
            return buffDef.Kind == BuffKind.Instant ? now.AddSeconds(1) : null;
        }

        var end = now.AddSeconds(duration + Math.Max(0, bonusSeconds));
        if (!buffDef.AlignToReset)
        {
            return end;
        }

        var aligned = end.Date.AddHours(Math.Clamp(resetHour, 0, LastHourOfDay));
        if (aligned > end)
        {
            aligned = aligned.AddDays(-1);
        }

        if (rounding == BuffAlignRounding.After && aligned < end)
        {
            aligned = aligned.AddDays(1);
        }

        return aligned > now ? aligned : end;
    }

    private static BuffAttachResult Update(
        BuffHolder holder,
        BuffDef buffDef,
        int level,
        BuffCaster caster,
        DateTime now,
        Func<int, DateTime?> endAt,
        List<ActiveBuff> removed)
    {
        // BuffType 0 has no attach / refresh logic: every application is a fresh (one-second) buff that applies its effects
        if (buffDef.Kind == BuffKind.Instant
            || !holder.Buffs.TryGetValue(buffDef.Id, out var existing)
            || !(existing.Infinite || existing.EndsAt > now))
        {
            return new(BuffAttachOutcome.Attached, Create(holder, buffDef, level, caster, now, endAt));
        }

        if (buffDef.IgnoresReapply)
        {
            return new(BuffAttachOutcome.Ignored, existing);
        }

        if (buffDef.MaxStacks > 0)
        {
            return Stack(existing, buffDef, level, caster, endAt);
        }

        if (existing.Level == level)
        {
            return Refresh(existing, endAt(level), caster.AttackId);
        }

        holder.Buffs.Remove(buffDef.Id);
        removed.Add(existing);

        return new(BuffAttachOutcome.Replaced, Create(holder, buffDef, level, caster, now, endAt));
    }

    /// <summary>Below max: one more stack at the new level with a full timer; at max only the timer is reset.</summary>
    private static BuffAttachResult Stack(
        ActiveBuff existing,
        BuffDef buffDef,
        int level,
        BuffCaster caster,
        Func<int, DateTime?> endAt)
    {
        if (existing.Stacks >= buffDef.MaxStacks)
        {
            return Refresh(existing, endAt(existing.Level), null);
        }

        existing.Stacks = Math.Min(buffDef.MaxStacks, existing.Stacks + 1);
        existing.Level = level;
        existing.EndsAt = endAt(level);
        existing.AttackId = caster.AttackId;

        return new(BuffAttachOutcome.Stacked, existing);
    }

    /// <summary>
    /// Reset a finite buff's timer to the full duration (and its attack id when given); an infinite one is left alone.
    /// </summary>
    private static BuffAttachResult Refresh(ActiveBuff buff, DateTime? end, uint? attackId)
    {
        if (buff.Infinite)
        {
            return new(BuffAttachOutcome.Ignored, buff);
        }

        buff.EndsAt = end;
        if (attackId is { } newAttackId)
        {
            buff.AttackId = newAttackId;
        }

        return new(BuffAttachOutcome.Refreshed, buff);
    }

    private static ActiveBuff Create(
        BuffHolder holder,
        BuffDef buffDef,
        int level,
        BuffCaster caster,
        DateTime now,
        Func<int, DateTime?> endAt)
    {
        var buff = new ActiveBuff
        {
            Def = buffDef,
            Level = level,
            AttachedAt = now,
            NextTickAt = now + BuffRegistry.PeriodicInterval,
            EndsAt = endAt(level),
            OwnerType = caster.Type,
            OwnerUid = caster.Uid,
            OwnerAttack = caster.Attack,
            AttackId = caster.AttackId,
        };
        holder.Buffs[buffDef.Id] = buff;

        return buff;
    }

    /// <summary>
    /// detachBuffID (new buffs only) and the attach-time states: 4036 dispel, 4002 cleanse, 4048 remove-state.
    /// </summary>
    private static void RunStates(BuffHolder holder, ActiveBuff buff, bool isNew, List<ActiveBuff> removed)
    {
        var buffDef = buff.Def;

        if (isNew)
        {
            foreach (var detachId in buffDef.DetachIds)
            {
                if (detachId != buffDef.Id && holder.Buffs.Remove(detachId, out var gone))
                {
                    removed.Add(gone);
                }
            }
        }

        foreach (var effect in buffDef.States)
        {
            var removes = RemovalTest(effect);
            if (removes is null)
            {
                continue;
            }

            var victims = holder.Buffs.Values.Where(other => other != buff && removes(other)).ToList();
            foreach (var victim in victims)
            {
                if (holder.Buffs.Remove(victim.Id))
                {
                    removed.Add(victim);
                }
            }
        }
    }

    /// <summary>Which other buffs an attach-time state removes (null when the state removes nothing).</summary>
    private static Func<ActiveBuff, bool>? RemovalTest(BuffEffect effect) => effect.Index switch
    {
        BuffEffectId.Dispel => other => other.Def.IsBuff,
        BuffEffectId.ImmuneDebuff => other => other.Def.IsDebuff,
        BuffEffectId.RemoveState when effect.Value > 0 => other => other.Def.HasState((int)effect.Value),
        _ => null,
    };
}
