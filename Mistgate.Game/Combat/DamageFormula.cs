
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat;

/// <summary>
/// Damage model. The retail formula runs on the server only; this follows what the client data pins down:
/// the SYSTEM_DATA constants (<see cref="CombatConstants"/>), the SKILL / SKILL_ATTACK
/// physical / spell split (<see cref="SkillDamage"/>), STATUS units (ratings, percent stats in 1/10000) and the MONSTER flat
/// statuses 144 / 145.
///   hit    = rand &lt; clamp(Base_Accuracy/1000 + (Accuracy(+181 vs normal monster) - EVA(+182)) / 10000, Min_Accuracy/10000, 1)
///   raw    = per part: max(atk x mul + add - def x <see cref="DefenseFactor"/>, part x Per_Battle_Diff_Min/10000);
///            PvE adds 144 - 145 (floored the same way)
///   amp    = all 46 - 47 + monster/boss 40|41 - 42|43 + skill 44 - 45 | normal attack 159 - 160 (floored at Per_NormalAtk_Min),
///            clamped to the context pair (Per_UserToMonster_*, Per_BossToUser_* ...) and Damage_Amplify_Max;
///            multiplier (10000 + amp) / 10000, at least Per_Buff_Battle_Diff_Min / 10000
///   crit   = Base_Critical/1000 + (CRIT - CRIT EVA) / 10000, soft cap Per_Critical_Max (Per_Critical_Max_Apply above it);
///            x (1 + Base_CriticalOutcome/1000 + (CRIT DMG 32 - CRIT DMG Reduction 33) / 10000)
///   player victims: the part of a hit above HPOverPer of max HP counts at HPOverDamagePer
///   spread = +/- <see cref="SpreadRange"/>
/// Buffs: a player's buff stats are already in its CharacterStats; a monster's buff STATUS modifiers adjust its attack /
/// defense (Add 20/22/24/26 then Ratio 21/23/25/27), accuracy / EVA (28/29), critical (30/31) and all-damage (46/47, ratio 74/75).
/// </summary>
public static class DamageFormula
{
    /// <summary>Share of the defense subtracted from an attack part. Inferred: no client data fixes it.</summary>
    public const double DefenseFactor = 0.5;

    /// <summary>Random damage spread (+/- 10 %). Inferred: kept until measured against the live server.</summary>
    public const double SpreadRange = 0.10;

    /// <summary>STATUS ids of a monster's buff modifiers (see the class summary).</summary>
    private const int BuffPhysicalAttackAdd = 20, BuffPhysicalAttackRatio = 21;
    private const int BuffMagicAttackAdd = 22, BuffMagicAttackRatio = 23;
    private const int BuffPhysicalDefenseAdd = 24, BuffPhysicalDefenseRatio = 25;
    private const int BuffMagicDefenseAdd = 26, BuffMagicDefenseRatio = 27;
    private const int BuffAccuracy = 28, BuffDodge = 29;
    private const int BuffCritical = 30, BuffAvoidCritical = 31;
    private const int BuffAllDamage = 46, BuffDefAllDamage = 47;
    private const int BuffAllDamageRatio = 74, BuffDefAllDamageRatio = 75;

    private const double PerMille = 1000.0;
    private const double PerTenThousand = 10000.0;

    public static DamageRoll PlayerVsMonster(
        CombatConstants constants,
        Random random,
        CharacterStats? stats,
        int fallbackAttack,
        SkillDamage skill,
        MonsterTemplate template,
        IReadOnlyDictionary<int, long>? monsterBuffs = null)
    {
        var boss = template.IsBoss;
        var accuracy = (stats?.Accuracy ?? 0) + (boss ? 0 : stats?.Get(StatusId.AccuracyVsNormalMonster) ?? 0);
        var dodge = template.Dodge + BuffValue(monsterBuffs, BuffDodge);

        if (!(random.NextDouble() < HitChance(constants, accuracy, dodge)))
        {
            return DamageRoll.Miss;
        }

        long physicalAttack = stats?.PhysicalAttack ?? fallbackAttack;
        long magicAttack = stats?.MagicAttack ?? fallbackAttack;
        var physicalDefense = Mod(
            template.PhysicalDefense, monsterBuffs, BuffPhysicalDefenseAdd, BuffPhysicalDefenseRatio);
        var magicDefense = Mod(template.MagicDefense, monsterBuffs, BuffMagicDefenseAdd, BuffMagicDefenseRatio);

        var raw = RawDamage(constants, skill, physicalAttack, magicAttack, physicalDefense, magicDefense);
        raw = Flat(constants, raw, (stats?.Get(StatusId.MonAttackDamage) ?? 0) - template.MonDefense);

        var attackerAmplify = stats is null ? 0 : (boss ? stats.BossAttack : stats.MonsterAttack) + stats.AllDamage;
        var defenderAmplify = template.DefAllDamage + BuffValue(monsterBuffs, BuffDefAllDamage);
        var kindAmplify = KindAmplify(
            constants,
            skill.IsSkill,
            stats?.SkillDamage ?? 0,
            template.DefSkillDamage,
            stats?.Get(StatusId.AtkNormalAtkDamage) ?? 0,
            0);
        var amplify = attackerAmplify - defenderAmplify + kindAmplify;

        var context = boss ? DamageContext.UserToBoss : DamageContext.UserToMonster;
        var multiplier = AmplifyMultiplier(constants, context, amplify)
                         * (10000 - BuffValue(monsterBuffs, BuffDefAllDamageRatio))
                         / PerTenThousand;

        var avoidCritical = template.AvoidCritical + BuffValue(monsterBuffs, BuffAvoidCritical);
        var critical = random.NextDouble() < CritChance(constants, stats?.Critical ?? 0, avoidCritical);
        var criticalMultiplier = critical
            ? CritMultiplier(constants, stats?.CriticalDamage ?? 0, template.DefCriticalOutcome)
            : 1.0;

        var damage = raw * multiplier * criticalMultiplier * Spread(random);
        if (constants.MonsterKillFloor)
        {
            var gradeDivisor = 4.0 + 2.0 * Math.Clamp(template.Grade - 1, 0, 6);
            var floor = template.MaxHp / gradeDivisor * criticalMultiplier * Spread(random);
            damage = Math.Max(damage, floor);
        }

        return new DamageRoll((long)Math.Max(1, damage), true, critical);
    }

    public static DamageRoll MonsterVsPlayer(
        CombatConstants constants,
        Random random,
        MonsterTemplate template,
        MonsterAttack? attack,
        PlayerCombatProfile? profile,
        int victimMaxHp,
        IReadOnlyDictionary<int, long>? monsterBuffs = null)
    {
        var boss = template.IsBoss;
        var accuracy = template.Accuracy + BuffValue(monsterBuffs, BuffAccuracy);
        var dodge = (profile?.Dodge ?? 0) + (boss ? 0 : profile?.DodgeVsMonster ?? 0);

        if (!(random.NextDouble() < HitChance(constants, accuracy, dodge)))
        {
            return DamageRoll.Miss;
        }

        var skill = attack?.Damage ?? SkillDamage.None;
        var physicalAttack = Mod(template.PhysicalAttack, monsterBuffs, BuffPhysicalAttackAdd, BuffPhysicalAttackRatio);
        var magicAttack = Mod(template.MagicAttack, monsterBuffs, BuffMagicAttackAdd, BuffMagicAttackRatio);

        var raw = RawDamage(
            constants,
            skill,
            physicalAttack,
            magicAttack,
            profile?.PhysicalDefense ?? 0,
            profile?.MagicDefense ?? 0);
        raw = Flat(constants, raw, template.MonAttackDamage - (profile?.MonDefense ?? 0));

        var attackerAmplify = template.AtkAllDamage + BuffValue(monsterBuffs, BuffAllDamage);
        var defenderAmplify = profile is null
            ? 0
            : (boss ? profile.DefBoss : profile.DefNormalMonster) + profile.DefAll;
        var kindAmplify = KindAmplify(
            constants,
            skill.IsSkill,
            template.AtkSkillDamage,
            profile?.DefSkill ?? 0,
            0,
            profile?.DefNormalAttack ?? 0);
        var amplify = attackerAmplify - defenderAmplify + kindAmplify;

        var context = boss ? DamageContext.BossToUser : DamageContext.MonsterToUser;
        var multiplier = AmplifyMultiplier(constants, context, amplify)
                         * (10000 + BuffValue(monsterBuffs, BuffAllDamageRatio))
                         / PerTenThousand;

        var monsterCritical = template.Critical + BuffValue(monsterBuffs, BuffCritical);
        var critical = random.NextDouble() < CritChance(constants, monsterCritical, profile?.AvoidCritical ?? 0);
        var criticalMultiplier = critical
            ? CritMultiplier(constants, template.CriticalOutcome, profile?.DefCriticalOutcome ?? 0)
            : 1.0;

        var damage = HpSoftCap(constants, raw * multiplier * criticalMultiplier * Spread(random), victimMaxHp);

        return new DamageRoll((long)Math.Max(1, damage), true, critical);
    }

    /// <summary>
    /// Hit chance: Base_Accuracy (per-mille) + rating difference / 10000, at least Min_Accuracy (per-10000), at most 1.
    /// </summary>
    public static double HitChance(CombatConstants constants, long accuracy, long dodge)
    {
        var chance = constants.BaseAccuracy / PerMille + (accuracy - dodge) / PerTenThousand;

        return Math.Clamp(chance, constants.MinAccuracy / PerTenThousand, 1.0);
    }

    /// <summary>
    /// Crit chance: Base_Critical (per-mille) + rating difference / 10000; above Per_Critical_Max only
    /// Per_Critical_Max_Apply counts.
    /// </summary>
    public static double CritChance(CombatConstants constants, long critical, long avoidCritical)
    {
        var chance = constants.BaseCritical / PerMille + (critical - avoidCritical) / PerTenThousand;
        var cap = constants.PerCriticalMax / PerTenThousand;

        if (chance > cap)
        {
            chance = cap + (chance - cap) * constants.PerCriticalMaxApply / PerTenThousand;
        }

        return Math.Clamp(chance, 0, 1);
    }

    /// <summary>
    /// Crit multiplier: 1 + Base_CriticalOutcome (per-mille) + (CRIT DMG Boost 32 - CRIT DMG Reduction 33) / 10000,
    /// at least 1.
    /// </summary>
    public static double CritMultiplier(CombatConstants constants, long critDamage, long critDamageReduction)
    {
        var multiplier = 1
            + constants.BaseCriticalOutcome / PerMille
            + (critDamage - critDamageReduction) / PerTenThousand;

        return Math.Max(1.0, multiplier);
    }

    /// <summary>
    /// Bash multiplier: 1 + Base_Smite (per-mille) + <paramref name="bashAmplify"/> (Bash ATK DMG Boost and the bash damage of
    /// the passives that fired, per 10000), the bonus at most Smite_Amplify_Max. With the default Base_Smite a bash deals
    /// +50 %, and a "+15 %" bash passive makes it +65 %.
    /// </summary>
    public static double BashMultiplier(CombatConstants constants, long bashAmplify)
    {
        var bonus = constants.BaseSmite / PerMille + bashAmplify / PerTenThousand;

        return 1 + Math.Clamp(bonus, 0, constants.SmiteAmplifyMax / PerTenThousand);
    }

    /// <summary>One attack part after defense: never below Per_Battle_Diff_Min of the part.</summary>
    public static double Mitigate(CombatConstants constants, double part, long defense)
    {
        if (part <= 0)
        {
            return 0;
        }

        return Math.Max(part - defense * DefenseFactor, part * constants.PerBattleDiffMin / PerTenThousand);
    }

    /// <summary>
    /// Physical and spell parts of <paramref name="skill"/> (an empty row uses the higher attack at 100 %), each mitigated.
    /// </summary>
    public static double RawDamage(
        CombatConstants constants,
        SkillDamage skill,
        long patk,
        long matk,
        long pdef,
        long mdef)
    {
        if (skill.IsEmpty)
        {
            return matk > patk ? Mitigate(constants, matk, mdef) : Mitigate(constants, Math.Max(1, patk), pdef);
        }

        var physical = skill.HasPhysical ? Mitigate(constants, patk * skill.PhysicalMul + skill.PhysicalAdd, pdef) : 0;
        var magic = skill.HasMagic ? Mitigate(constants, matk * skill.MagicMul + skill.MagicAdd, mdef) : 0;

        return physical + magic;
    }

    /// <summary>Flat PvE statuses (144 attacker - 145 defender) on the raw damage, never below Per_Battle_Diff_Min of it.</summary>
    public static double Flat(CombatConstants constants, double raw, long flat) =>
        Math.Max(raw + flat, raw * constants.PerBattleDiffMin / PerTenThousand);

    /// <summary>Skill 44 - 45 for skills; normal attack 159 - 160, never below Per_NormalAtk_Min.</summary>
    public static long KindAmplify(
        CombatConstants constants,
        bool isSkill,
        long skillAtk,
        long skillDef,
        long normalAtk,
        long normalDef) =>
        isSkill ? skillAtk - skillDef : Math.Max(normalAtk - normalDef, constants.PerNormalAtkMin);

    /// <summary>
    /// Amplify sum clamped to the context pair and Damage_Amplify_Max, as a multiplier (at least Per_Buff_Battle_Diff_Min).
    /// </summary>
    public static double AmplifyMultiplier(CombatConstants constants, DamageContext ctx, long amplify)
    {
        var (min, max) = constants.AmplifyRange(ctx);
        var clamped = Math.Min(Math.Clamp(amplify, min, max), constants.DamageAmplifyMax);

        return Math.Max((PerTenThousand + clamped) / PerTenThousand, constants.PerBuffBattleDiffMin / PerTenThousand);
    }

    /// <summary>The part of a hit above HPOverPer of the victim's max HP counts at HPOverDamagePer (inferred role).</summary>
    public static double HpSoftCap(CombatConstants constants, double damage, long maxHp)
    {
        var cap = maxHp * constants.HpOverPer / PerTenThousand;
        if (maxHp <= 0 || damage <= cap)
        {
            return damage;
        }

        return cap + (damage - cap) * constants.HpOverDamagePer / PerTenThousand;
    }

    /// <summary>A monster base stat with its buff Add / Ratio (1/10000) STATUS modifiers.</summary>
    public static long Mod(long value, IReadOnlyDictionary<int, long>? buffs, int addId, int ratioId)
    {
        if (buffs is null || buffs.Count == 0)
        {
            return value;
        }

        return Math.Max(0, (value + BuffValue(buffs, addId)) * (10000 + BuffValue(buffs, ratioId)) / 10000);
    }

    public static double Spread(Random random) => 1 - SpreadRange + random.NextDouble() * 2 * SpreadRange;

    private static long BuffValue(IReadOnlyDictionary<int, long>? buffs, int id) => buffs?.GetValueOrDefault(id) ?? 0;
}
