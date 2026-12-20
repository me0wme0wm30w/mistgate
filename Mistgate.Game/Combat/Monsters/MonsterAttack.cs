
namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// A monster attack (SKILL_ATTACK row): its physical / spell damage split (<see cref="SkillDamage.FromAttack"/>), first impact
/// (ImpactTime) and animation length (AniTime) in seconds, reach (AttackDistanceMax, 0 = the monster's AttackRange).
/// </summary>
public sealed record MonsterAttack(int AttackId, SkillDamage Damage, float Impact, float AniTime, float Range);
