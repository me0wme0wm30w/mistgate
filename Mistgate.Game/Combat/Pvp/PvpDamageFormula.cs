using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat.Pvp;

/// <summary>
/// Player -> player damage, the <see cref="DamageFormula"/> model with both sides' character stats (buffs included):
///   hit    = Accuracy (+162 against a chaotic target) against EVA
///   raw    = physical / spell parts against the victim's defenses 24 / 26 (no PvE flat statuses)
///   amp    = PvP DMG 38 + All DMG 46 (+150 against a chaotic target, +152 against a wanted one) - PvP DMG Reduction 39
///            - All DMG Reduction 47
///            + skill 44 - 45 | normal attack 159 - 160, clamped to Per_PvP_Min/MaxAmplify and Damage_Amplify_Max;
///            then x (10000 + PvP DMG ratio 66 - PvP DMG Reduction ratio 67) / 10000
///   crit   = CRIT (+163 against a chaotic target) against CRIT EVA, CRIT DMG 32 against CRIT DMG Reduction 33
///   the victim's HP soft cap and the random spread as for monster hits.
/// </summary>
public static class PvpDamageFormula
{
    private const double PerTenThousand = 10000.0;

    public static DamageRoll PlayerVsPlayer(
        CombatConstants constants,
        Random random,
        CharacterStats? attacker,
        int fallbackAttack,
        SkillDamage skill,
        CharacterStats? victim,
        int victimMaxHp,
        PvpTargetTraits traits)
    {
        var victimChaotic = traits.Chaotic;
        var accuracy = (attacker?.Accuracy ?? 0) + (victimChaotic ? attacker?.Get(StatusId.AccuracyVsChaotic) ?? 0 : 0);
        if (!(random.NextDouble() < DamageFormula.HitChance(constants, accuracy, victim?.Evasion ?? 0)))
        {
            return DamageRoll.Miss;
        }

        var raw = DamageFormula.RawDamage(
            constants,
            skill,
            attacker?.PhysicalAttack ?? fallbackAttack,
            attacker?.MagicAttack ?? fallbackAttack,
            victim?.PhysicalDefense ?? 0,
            victim?.MagicDefense ?? 0);

        var multiplier = DamageFormula.AmplifyMultiplier(
                             constants,
                             DamageContext.PvP,
                             Amplify(constants, attacker, skill, victim, traits))
                         * RatioMultiplier(attacker, victim);

        var critical = attacker?.Critical ?? 0;
        if (victimChaotic)
        {
            critical += attacker?.Get(StatusId.CriticalVsChaotic) ?? 0;
        }

        var isCritical = random.NextDouble() < DamageFormula.CritChance(constants, critical, victim?.AvoidCritical ?? 0);
        var criticalMultiplier = isCritical
            ? DamageFormula.CritMultiplier(constants, attacker?.CriticalDamage ?? 0, victim?.CriticalDamageReduction ?? 0)
            : 1.0;

        var damage = DamageFormula.HpSoftCap(constants, raw * multiplier * criticalMultiplier * DamageFormula.Spread(random), victimMaxHp);

        return new DamageRoll((long)Math.Max(1, damage), true, isCritical);
    }

    /// <summary>The amplify sum before the PvP clamp.</summary>
    public static long Amplify(
        CombatConstants constants,
        CharacterStats? attacker,
        SkillDamage skill,
        CharacterStats? victim,
        PvpTargetTraits traits)
    {
        var attackerAmplify = (attacker?.PvpAttack ?? 0) + (attacker?.AllDamage ?? 0);
        if (traits.Chaotic)
        {
            attackerAmplify += attacker?.Get(StatusId.AtkChaoticDamage) ?? 0;
        }

        if (traits.Wanted)
        {
            attackerAmplify += attacker?.Get(StatusId.AtkWantedDamage) ?? 0;
        }

        var defenderAmplify = (victim?.PvpDefense ?? 0) + (victim?.AllDefense ?? 0);
        var kindAmplify = DamageFormula.KindAmplify(
            constants,
            skill.IsSkill,
            attacker?.SkillDamage ?? 0,
            victim?.SkillDefense ?? 0,
            attacker?.Get(StatusId.AtkNormalAtkDamage) ?? 0,
            victim?.Get(StatusId.DefNormalAtkDamage) ?? 0);

        return attackerAmplify - defenderAmplify + kindAmplify;
    }

    /// <summary>PvP DMG ratio of the attacker against the victim's PvP DMG Reduction ratio, never below 0.</summary>
    public static double RatioMultiplier(CharacterStats? attacker, CharacterStats? victim)
    {
        var ratio = (attacker?.Get(StatusId.RatioAtkPvpDamage) ?? 0) - (victim?.Get(StatusId.RatioDefPvpDamage) ?? 0);

        return Math.Max(0, (PerTenThousand + ratio) / PerTenThousand);
    }
}
