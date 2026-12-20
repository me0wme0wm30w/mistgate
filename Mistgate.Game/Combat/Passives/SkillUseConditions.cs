using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// The "on use" conditions of triggered passives (PassiveType 4): plain casts (131, 134, 135), casts of an Ultimate (138),
/// casts while held by crowd control type ConditionValue01 (137) and casts while carrying buff ConditionValue01 (139).
/// Abilities of a fired "on use" passive: 39 = recover value / 10000 of max HP ("upon casting, recovers self's HP by 10 %").
/// </summary>
public static class SkillUseConditions
{
    /// <summary>Instant heal of value / 10000 of the caster's max HP.</summary>
    public const int HealAbility = 39;

    private const int SkillUseFamily = 4;

    public static bool IsSkillUse(ConditionalPassive passive) =>
        passive.PassiveType == SkillUseFamily
        || passive.Condition is PassiveCondition.OnSkillUse or PassiveCondition.OnSkillUseLowestHpAlly
            or PassiveCondition.OnSkillUseParty or PassiveCondition.OnSkillUseWhileControlled
            or PassiveCondition.OnUltimate or PassiveCondition.OnSkillUseWithOwnBuff;

    /// <summary>Whether the passive fires on this cast.</summary>
    public static bool Matches(ConditionalPassive passive, SkillUseTrigger trigger) => passive.Condition switch
    {
        PassiveCondition.OnSkillUse or PassiveCondition.OnSkillUseLowestHpAlly or PassiveCondition.OnSkillUseParty => true,
        PassiveCondition.OnSkillUseWhileControlled => trigger.OwnControl != 0 && trigger.OwnControl == passive.ConditionValue1,
        PassiveCondition.OnUltimate => trigger.Ultimate,
        PassiveCondition.OnSkillUseWithOwnBuff => trigger.OwnBuffs.Has(passive.ConditionValue1),
        _ => false,
    };

    /// <summary>Share of the caster's max HP the fired passives recover.</summary>
    public static double Heal(IEnumerable<ConditionalPassive> fired) =>
        fired
            .SelectMany(passive => passive.Abilities)
            .Where(ability => ability.Type == HealAbility)
            .Sum(ability => ability.Value) / 10000.0;
}
