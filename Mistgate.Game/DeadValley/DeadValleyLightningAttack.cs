namespace Mistgate.Game.DeadValley;

/// <summary>
/// The attack a Great Lightning Circle keeps casting: its MONSTER normal attack and the SKILL_ATTACK rows chained to it
/// (NextAttackLink), one impact per second (<paramref name="Chain"/> holds their attack ids in order).
/// <paramref name="Reach"/> is AttackDistanceMax, <paramref name="Width"/> AttackWidth (strips only) and
/// <paramref name="Buffs"/> the Buff column every struck fighter gets.
/// </summary>
public sealed record DeadValleyLightningAttack(
    int[] Chain,
    DeadValleyLightningShape Shape,
    float Reach,
    float Width,
    int[] Buffs);
