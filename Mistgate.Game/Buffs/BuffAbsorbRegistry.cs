using Mistgate.Game.World;

namespace Mistgate.Game.Buffs;

/// <summary>Incoming damage through the victim's 40xx states (shields, immunities, reflect, last-stand states).</summary>
public sealed class BuffAbsorbRegistry(BuffStateRegistry state, BuffBroadcastRegistry broadcast)
{
    private const long RatioDenominator = 10000;

    /// <summary>Magic Shield cuts at most 90 % of the damage.</summary>
    private const long MaxShieldRatio = 9000;

    /// <summary>
    /// Incoming damage through the victim's states: invincible / damage immunity / sealed -> 0, Magic Shield (4011) cuts
    /// value / 10000 (max 90 %), Ricochet (4013) reflects value / 10000 back (<paramref name="reflected"/>), Immortal (4006)
    /// keeps 1 HP, Undying (4014) saves from one fatal blow and is used up.
    /// </summary>
    public long AbsorbDamage(AoiKey victim, long damage, int currentHp, out long reflected)
    {
        var absorbed = AbsorbPlayerDamage(victim, damage, currentHp, out reflected, out var keepsOneHp);

        return keepsOneHp ? Math.Max(0, currentHp - 1) : absorbed;
    }

    /// <summary>
    /// The same for a player, whose HP blows take in one guarded step: a fatal blow an Immortal or Undying state saves
    /// from is not cut here; <paramref name="keepsOneHp"/> tells the caller to take it with a 1 HP floor
    /// (PlayerEntity.TakeDamage), so blows landing together cannot get past the state.
    /// </summary>
    public long AbsorbPlayerDamage(AoiKey victim, long damage, int currentHp, out long reflected, out bool keepsOneHp)
    {
        reflected = 0;
        keepsOneHp = false;
        if (damage <= 0 || !state.TryGet(victim, out var holder))
        {
            return Math.Max(0, damage);
        }

        ActiveBuff? usedUp = null;
        lock (holder)
        {
            if (holder.Buffs.Count == 0)
            {
                return damage;
            }

            var states = holder.Buffs.Values
                .SelectMany(buff => buff.Def.States.Select(effect => (Buff: buff, Effect: effect)))
                .ToList();

            bool immune = states.Any(entry =>
                entry.Effect.Index is BuffEffectId.Invincible or BuffEffectId.ImmuneDamage or BuffEffectId.Sealed);
            if (immune)
            {
                return 0;
            }

            var shield = SumOf(states, BuffEffectId.DamageShield);
            if (shield > 0)
            {
                damage = damage * (RatioDenominator - Math.Min(MaxShieldRatio, shield)) / RatioDenominator;
            }

            var reflect = SumOf(states, BuffEffectId.Reflect);
            if (reflect > 0)
            {
                reflected = damage * reflect / RatioDenominator;
            }

            if (damage >= currentHp)
            {
                (keepsOneHp, usedUp) = SurviveFatalBlow(holder, states);
            }
        }

        if (usedUp is not null)
        {
            _ = broadcast.SendDetachAsync(victim, holder, usedUp.Id);
        }

        return Math.Max(0, damage);
    }

    /// <summary>
    /// Whether a fatal blow keeps 1 HP: Immortal always does; otherwise an Undying buff does once and is removed (the
    /// buff used up).
    /// </summary>
    private static (bool KeepsOneHp, ActiveBuff? UsedUp) SurviveFatalBlow(
        BuffHolder holder,
        List<(ActiveBuff Buff, BuffEffect Effect)> states)
    {
        if (states.Any(entry => entry.Effect.Index == BuffEffectId.Immortal))
        {
            return (true, null);
        }

        if (states.FirstOrDefault(entry => entry.Effect.Index == BuffEffectId.Undying).Buff is { } undying)
        {
            holder.Buffs.Remove(undying.Id);

            return (true, undying);
        }

        return (false, null);
    }

    private static long SumOf(List<(ActiveBuff Buff, BuffEffect Effect)> states, int stateIndex)
    {
        return states
            .Where(entry => entry.Effect.Index == stateIndex)
            .Sum(entry => entry.Buff.ValueOf(entry.Effect));
    }
}
