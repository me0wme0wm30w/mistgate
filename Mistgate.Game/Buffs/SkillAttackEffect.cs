
namespace Mistgate.Game.Buffs;

/// <summary>
/// What a SKILL_ATTACK row (player skill step or monster attack) does besides damage: the buffs it attaches (Buff column;
/// each buff's BuffTarget decides self or target) and its crowd control (CrowdControlType, CrowdControlTime seconds, CCBuff).
/// </summary>
public sealed record SkillAttackEffect(
    int AttackId,
    int SkillId,
    int[] Buffs,
    int CrowdControlType,
    float CrowdControlTime,
    int CrowdControlBuff)
{
    /// <summary>
    /// CrowdControlType values that take the target out of action (2 stun, 4 bind/freeze, 6 knock-down); 1 is a hit flinch,
    /// 5 a knock-back.
    /// </summary>
    public bool Disables => CrowdControlType is 2 or 4 or 6 && CrowdControlTime > 0;

    /// <summary>Dragon rage the attacker gains with this attack (AttackRagePoint).</summary>
    public int AttackRagePoint { get; init; }

    /// <summary>Dragon rage a player struck by this attack gains (HitRagePoint).</summary>
    public int HitRagePoint { get; init; }

    /// <summary>
    /// Most targets the attack hits: TargetValue, or PenetrateCount for a piercing shot when larger; at least 1 (a row
    /// that names no count hits a single target).
    /// </summary>
    public int MaxTargets { get; init; } = 1;

    /// <summary>
    /// How far from the caster the attack reaches: the larger of TargetDistanceMax (target pick) and AttackDistanceMax
    /// (hit area), plus the distance the attack moves the caster (MoveRange, either way).
    /// </summary>
    public float Reach { get; init; }

    /// <summary>How far the attack moves the caster, either way (MoveRange).</summary>
    public float MoveRange { get; init; }
}
