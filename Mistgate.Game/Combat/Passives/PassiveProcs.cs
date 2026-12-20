using Mistgate.Game.Buffs;
using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// Pure rules of triggered passives (SKILL_PASSIVE with a CastingCondition): which hit each condition reacts to, and what a
/// fired passive does besides its BuffLink / BuffLink1 buffs. For triggered passives AbilityType_n reads as follows (official
/// tooltips): 21 and 38 "+value / 10000 DMG" on the triggering hit (209001 "increase DMG by 30 %", 204035 ranged "+2 %"),
/// 57 "+value / 10000 bash DMG" (the "Bash occurs and DMG Boost" of skill passives), 59 "+value / 10000 crit DMG" on a crit
/// (204033 "double CRIT ATK DMG"), 29 "recover value / 10000 of the damage dealt" (210221), 58 "reflect value / 10000 of the
/// damage taken back to the attacking character" (210031 "reflect 2x the damage they have taken ... only against characters").
/// </summary>
public static class PassiveProcs
{
    public const int DamageBonusAbility = 21;
    public const int ExtraDamageAbility = 38;
    public const int LifeStealAbility = 29;
    public const int BashDamageAbility = 57;
    public const int CriticalDamageAbility = 59;
    public const int ReflectAbility = 58;

    /// <summary>
    /// BuffTargetType: the linked buffs go to the opponent (1), the passive's owner (2), the owner's nearby party members except
    /// the owner (3: 3503 "recovers party members' HP ... (except yourself)") or the owner and them (4: 3501 "Party's ...").
    /// </summary>
    public const int BuffOnOpponent = 1;
    public const int BuffOnOwner = 2;
    public const int BuffOnPartyOthers = 3;
    public const int BuffOnParty = 4;

    private const double PerTenThousand = 10000.0;

    /// <summary>Whether the passive reacts to the owner landing a hit (target state conditions: <see cref="AttackConditions"/>).</summary>
    public static bool MatchesAttack(ConditionalPassive passive, AttackTrigger trigger) => passive.Condition switch
    {
        PassiveCondition.OnAttack => true,
        PassiveCondition.OnAttackCharacter => trigger.TargetIsCharacter,
        PassiveCondition.OnAttackTargetHpAtMost or PassiveCondition.OnAttackTargetHpAtLeast =>
            TargetHpMatches(passive, trigger.TargetHp, trigger.TargetMaxHp),
        PassiveCondition.OnCritAttack => trigger.Critical,
        PassiveCondition.OnBashAttack or PassiveCondition.OnBashHeal => trigger.Bash,
        PassiveCondition.OnAttackTargetBuff => trigger.Target.Has(passive.ConditionValue1),
        PassiveCondition.OnRangedAttack => trigger.Distance >= passive.ConditionValue1,
        _ => AttackConditions.Matches(passive, trigger),
    };

    /// <summary>
    /// Whether the passive reacts to an attack on its owner: any landed hit, a hit leaving the owner at or below
    /// ConditionValue01 % HP, a crit hit, a hit of at least ConditionValue01 % of max HP, an evaded attack, a hit by a
    /// character, or a hit by a character while the owner carries buff ConditionValue01.
    /// </summary>
    public static bool MatchesDefense(ConditionalPassive passive, DefenseTrigger trigger) => passive.Condition switch
    {
        PassiveCondition.OnHit => trigger.Hit,
        PassiveCondition.OnHitSelfHpAtMost => trigger.Hit && trigger.Hp * 100 <= passive.ConditionValue1 * trigger.MaxHp,
        PassiveCondition.OnCritHit => trigger.Hit && trigger.Critical,
        PassiveCondition.OnBigHit => trigger.Hit && trigger.Damage * 100 >= passive.ConditionValue1 * trigger.MaxHp,
        PassiveCondition.OnEvade => !trigger.Hit,
        PassiveCondition.OnHitByCharacter => trigger.Hit && trigger.ByCharacter,
        PassiveCondition.OnHitByCharacterWithBuff =>
            trigger.Hit && trigger.ByCharacter && trigger.OwnBuffIds.Contains(passive.ConditionValue1),
        _ => false,
    };

    /// <summary>Fatal-damage passives that survive the blow (107); the delayed death of 241 is not handled.</summary>
    public static bool IsFatalDamage(ConditionalPassive passive) => passive.Condition == PassiveCondition.OnFatalDamage;

    public static bool IsKill(ConditionalPassive passive) => passive.Condition == PassiveCondition.OnKill;

    /// <summary>Kill passives of a defeated character: any kill (222) and character kills (226).</summary>
    public static bool IsCharacterKill(ConditionalPassive passive) =>
        passive.Condition is PassiveCondition.OnKill or PassiveCondition.OnKillCharacter;

    /// <summary>Passives that make the hit a bash when the target carries their buff (21, 31).</summary>
    public static bool IsTargetBuff(ConditionalPassive passive) => AttackConditions.MakesBash(passive);

    /// <summary>Passives fired by the crowd control a hit inflicts (224, ConditionValue01 = the crowd control type).</summary>
    public static bool IsControlDealt(ConditionalPassive passive) => passive.Condition == PassiveCondition.OnKnockdownDealt;

    /// <summary>Whether the target's HP (before the hit) meets the passive's threshold.</summary>
    public static bool TargetHpMatches(ConditionalPassive passive, long hp, long maxHp)
    {
        if (maxHp <= 0)
        {
            return false;
        }

        var percent = hp * 100.0 / maxHp;

        return passive.Condition switch
        {
            PassiveCondition.OnAttackTargetHpAtMost => percent <= passive.ConditionValue1,
            PassiveCondition.OnAttackTargetHpAtLeast => percent >= passive.ConditionValue1,
            _ => false,
        };
    }

    /// <summary>The ConditionPer % chance roll.</summary>
    public static bool RollChance(ConditionalPassive passive, Random random) =>
        passive.ChancePer >= 100 || random.NextDouble() * 100 < passive.ChancePer;

    /// <summary>Damage bonus (fraction) of the fired passives on the triggering hit.</summary>
    public static double DamageBonus(IEnumerable<ConditionalPassive> fired) =>
        Sum(fired, DamageBonusAbility, ExtraDamageAbility) / PerTenThousand;

    /// <summary>Extra crit damage (fraction of the hit) of the fired passives, applied to a crit only.</summary>
    public static double CriticalBonus(IEnumerable<ConditionalPassive> fired) =>
        Sum(fired, CriticalDamageAbility) / PerTenThousand;

    /// <summary>Bash damage (per 10000) of the fired passives, added to the bash multiplier.</summary>
    public static long BashAmplify(IEnumerable<ConditionalPassive> fired) => Sum(fired, BashDamageAbility);

    /// <summary>Share of the damage taken that goes back to the attacking character.</summary>
    public static double Reflect(IEnumerable<ConditionalPassive> fired) => Sum(fired, ReflectAbility) / PerTenThousand;

    /// <summary>Share of the damage dealt the owner recovers as HP.</summary>
    public static double LifeSteal(IEnumerable<ConditionalPassive> fired) => Sum(fired, LifeStealAbility) / PerTenThousand;

    /// <summary>Whether a linked buff goes to the passive's owner: BuffTargetType decides, else the buff's own BuffTarget.</summary>
    public static bool BuffOnOwnerSide(ConditionalPassive passive, BuffDef buff) => passive.BuffTargetType switch
    {
        BuffOnOwner or BuffOnPartyOthers or BuffOnParty => true,
        BuffOnOpponent => false,
        _ => buff.OnSelf,
    };

    private static long Sum(IEnumerable<ConditionalPassive> fired, params int[] abilityTypes) =>
        fired
            .SelectMany(passive => passive.Abilities)
            .Where(ability => abilityTypes.Contains(ability.Type))
            .Sum(ability => ability.Value);
}
