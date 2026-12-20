
namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// Combat-relevant MONSTER columns, with the attack lists resolved against SKILL_ATTACK. MonAttackDamage / MonDefense are the
/// flat statuses 144 / 145 ("Monster's DMG Boost / Reduction"); WalkSpeed / RunSpeed are cm/s.
/// </summary>
public sealed record MonsterTemplate(
    int MonsterId,
    int Level,
    int Grade,
    int MaxHp,
    int PhysicalAttack,
    int MagicAttack,
    int PhysicalDefense,
    int MagicDefense,
    int Accuracy,
    int Dodge,
    int Critical,
    int AvoidCritical,
    int CriticalOutcome,
    int AtkAllDamage,
    int DefAllDamage,
    int MonAttackDamage,
    int MonDefense,
    int DefCriticalOutcome,
    int AtkSkillDamage,
    int DefSkillDamage,
    long Exp,
    int DropItemId,
    int FsmIndex,
    float WalkSpeed,
    float RunSpeed,
    float ViewRange,
    float ActivityRange,
    float ActivityDelayMin,
    float ActivityDelayMax,
    float AttackRange,
    float LongAttackRange,
    float AttackDelayMin,
    float AttackDelayMax,
    int NormalAttackCountMin,
    int NormalAttackCountMax,
    MonsterAttack[] NormalAttacks,
    MonsterAttack[] SkillAttacks,
    int[][] SkillRates,
    MonsterAttack[] LongNormalAttacks,
    MonsterAttack[] LongSkillAttacks,
    int[][] LongSkillRates,
    float BodyClearSeconds)
{
    /// <summary>Grade from which a monster counts as a boss.</summary>
    private const int BossGrade = 3;

    /// <summary>
    /// The monster's body radius around its position (ServerCapsuleRadius, else CapsuleRadius, scaled by MonScale): a hit
    /// reaches it at its edge.
    /// </summary>
    public float Radius { get; init; }

    public int Attack => Math.Max(PhysicalAttack, MagicAttack);

    public bool IsBoss => Grade >= BossGrade;

    public int NormalAttack => NormalAttacks.Length > 0 ? NormalAttacks[0].AttackId : 0;
}
