using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// The attack conditions of triggered passives that read the target's or the owner's state rather than the hit itself
/// (see <see cref="PassiveCondition"/> for the evidence of each): the target's place in the target list, a back attack,
/// the crowd control holding the target, the monster grade, buff categories, buff pairs and buff stacks on either side.
/// </summary>
public static class AttackConditions
{
    /// <summary>Whether <paramref name="passive"/> holds for <paramref name="trigger"/> (false for conditions handled elsewhere).</summary>
    public static bool Matches(ConditionalPassive passive, AttackTrigger trigger)
    {
        var target = trigger.Target;
        var own = trigger.OwnBuffs;
        var first = passive.ConditionValue1;
        var second = passive.ConditionValue2;

        return passive.Condition switch
        {
            PassiveCondition.OnAttackNthTarget => trigger.TargetIndex == first,
            PassiveCondition.OnBackAttack => trigger.FromBehind,
            PassiveCondition.OnAttackControlledTarget => trigger.TargetControl != 0 && trigger.TargetControl == first,
            PassiveCondition.OnAttackMonster => !trigger.TargetIsCharacter && trigger.TargetGrade >= first,
            PassiveCondition.OnAttackMonsterUpToGrade => !trigger.TargetIsCharacter && trigger.TargetGrade <= first,
            PassiveCondition.OnAttackTargetBuffCategory => target.Categories.Contains(first),
            PassiveCondition.OnAttackTargetEitherBuff => target.Has(first) || target.Has(second),
            PassiveCondition.OnAttackTargetBothBuffs => target.Has(first) && target.Has(second),
            PassiveCondition.OnAttackTargetStacksAtLeast => target.Has(first) && target.StacksOf(first) >= second,
            PassiveCondition.OnAttackTargetStacks => target.Has(first) && target.StacksOf(first) == second,
            PassiveCondition.OnAttackCharacterStacks =>
                trigger.TargetIsCharacter && target.Has(first) && target.StacksOf(first) == second,
            PassiveCondition.OnAttackWhileOwnBuffCategory => own.Categories.Contains(first),
            PassiveCondition.OnAttackWithOwnStacks => own.Has(first) && own.StacksOf(first) == second,
            PassiveCondition.OnDamageDealt => true,
            _ => false,
        };
    }

    /// <summary>Whether a fired passive of this condition turns the hit into a bash (target carries the named buff).</summary>
    public static bool MakesBash(ConditionalPassive passive) =>
        passive.Condition is PassiveCondition.OnAttackTargetBuff or PassiveCondition.OnAttackTargetEitherBuff;

    /// <summary>Whether the target carries the buff(s) a bash-making passive names.</summary>
    public static bool BashBuffPresent(ConditionalPassive passive, BuffPicture target) => passive.Condition switch
    {
        PassiveCondition.OnAttackTargetBuff => target.Has(passive.ConditionValue1),
        PassiveCondition.OnAttackTargetEitherBuff => target.Has(passive.ConditionValue1) || target.Has(passive.ConditionValue2),
        _ => false,
    };

    /// <summary>
    /// Whether the target stands with its back to the attacker: the attacker lies more than 90 degrees off the target's facing
    /// (<paramref name="targetDegree"/>, yaw in degrees).
    /// </summary>
    public static bool IsBehind(float targetX, float targetY, float targetDegree, float attackerX, float attackerY)
    {
        var radians = targetDegree * MathF.PI / 180f;
        var towardX = attackerX - targetX;
        var towardY = attackerY - targetY;

        if (towardX == 0 && towardY == 0)
        {
            return false;
        }

        return MathF.Cos(radians) * towardX + MathF.Sin(radians) * towardY < 0;
    }
}
