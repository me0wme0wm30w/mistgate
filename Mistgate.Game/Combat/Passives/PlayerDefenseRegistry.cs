using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Stats;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// Defensive triggered passives of a player struck by a monster or a player (from the cached <see cref="PlayerCombatProfile"/>):
/// on hit, on a hit leaving the player at low HP, on a crit hit, on a big hit, on an evaded attack, on fatal damage, and
/// (character attackers only) on a hit by a character, alone or while carrying a given buff. A landed hit also fills the
/// victim's dragon rage gauge (<see cref="GainRage"/>). A fired
/// fatal-damage passive keeps the player alive at 1 HP for that hit; its buffs (Immortal) protect the following ones.
/// The passives fire under the monster lock; their buffs attach afterwards (<see cref="ApplyAsync"/>).
/// </summary>
public sealed class PlayerDefenseRegistry(
    PassiveTriggerRegistry triggers,
    PlayerCombatProfileRegistry profiles,
    PassiveEffectRegistry effects,
    VitalsRegenRegistry vitals)
{
    /// <summary>A landed hit fills the victim's dragon rage gauge by the attack's HitRagePoint.</summary>
    public void GainRage(PlayerEntity victim, SkillAttackEffect? attack, long damage)
    {
        if (damage > 0 && attack is { HitRagePoint: > 0 })
        {
            vitals.AddRage(victim.CharacterId, attack.HitRagePoint);
        }
    }

    /// <summary>
    /// The damage the victim really takes: a fatal blow is cut to leave 1 HP when a fatal-damage passive fires (added to
    /// <paramref name="fired"/>).
    /// </summary>
    public long SurviveFatal(PlayerEntity victim, long damage, DateTime now, Random random, List<ConditionalPassive> fired)
    {
        if (damage < victim.Hp || victim.Hp <= 1)
        {
            return damage;
        }

        var saved = triggers.Fire(victim.CharacterId, Triggers(victim).Where(PassiveProcs.IsFatalDamage), _ => true, now, random);
        if (saved.Count == 0)
        {
            return damage;
        }

        fired.AddRange(saved);

        return victim.Hp - 1;
    }

    /// <summary>The victim's passives that react to the attack once its damage is applied.</summary>
    public List<ConditionalPassive> OnStruck(PlayerEntity victim, DamageRoll roll, long damage, DateTime now, Random random)
    {
        return OnStruck(victim, new DefenseTrigger(roll.Hit, roll.Critical, damage, victim.Hp, victim.MaxHp), now, random);
    }

    /// <summary>The victim's passives that react to an attack described by <paramref name="trigger"/>.</summary>
    public List<ConditionalPassive> OnStruck(PlayerEntity victim, DefenseTrigger trigger, DateTime now, Random random)
    {
        return triggers.Fire(
            victim.CharacterId,
            Triggers(victim),
            passive => PassiveProcs.MatchesDefense(passive, trigger),
            now,
            random);
    }

    /// <summary>
    /// After a hit on the victim: its HP (<see cref="StruckAsync"/>), then the buffs of its passives that fired, cast by it.
    /// </summary>
    public async Task ApplyAsync(PlayerEntity victim, MonsterEntity attacker, IReadOnlyList<ConditionalPassive> fired)
    {
        await StruckAsync(victim);
        await effects.ApplyAsync(victim, attacker, fired);
    }

    /// <summary>The same when a player struck the victim.</summary>
    public async Task ApplyAsync(PlayerEntity victim, PlayerEntity attacker, IReadOnlyList<ConditionalPassive> fired)
    {
        await StruckAsync(victim);
        await effects.ApplyAsync(victim, attacker, fired);
    }

    /// <summary>
    /// The HP a hit left the player with, to it and its observers: CHANGE_INFO is what moves the HP bar, STRUCK only shows
    /// the damage.
    /// </summary>
    public Task StruckAsync(PlayerEntity player) => vitals.PushAsync(player);

    private IReadOnlyList<ConditionalPassive> Triggers(PlayerEntity victim) => profiles.Of(victim.CharacterId)?.Triggers ?? [];
}
