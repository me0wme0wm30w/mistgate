namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// What an attacking passive can react to on one landed hit: crit, bash, the target's HP before the hit, the distance
/// between attacker and target, the buffs the target carries and whether the target is a character (else a monster).
/// The init properties add the target's monster grade, its place in the attack's target list, whether it was struck from
/// behind, the crowd control holding it, its buffs with their stacks and categories, and the attacker's own buffs.
/// </summary>
public sealed record AttackTrigger(
    bool Critical,
    bool Bash,
    long TargetHp,
    long TargetMaxHp,
    float Distance,
    IReadOnlyCollection<int> TargetBuffIds)
{
    public bool TargetIsCharacter { get; init; }

    /// <summary>MONSTER.MonGrade of a monster target (1 = a normal monster).</summary>
    public int TargetGrade { get; init; } = 1;

    /// <summary>1-based place of the target in the attack's target list (0 = unknown).</summary>
    public int TargetIndex { get; init; }

    public bool FromBehind { get; init; }

    /// <summary>Crowd control type holding the target (2 stun, 4 freeze, 6 knock-down, 11 terrify; 0 = none).</summary>
    public int TargetControl { get; init; }

    /// <summary>The target's buffs with stacks and categories; when unset, <see cref="TargetBuffIds"/> once each.</summary>
    public BuffPicture? TargetBuffs { get; init; }

    /// <summary>The attacker's own buffs.</summary>
    public BuffPicture OwnBuffs { get; init; } = BuffPicture.Empty;

    /// <summary>The target's buffs as a picture (falls back on <see cref="TargetBuffIds"/>).</summary>
    public BuffPicture Target => TargetBuffs ?? BuffPicture.OfIds(TargetBuffIds);
}
