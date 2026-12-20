
namespace Mistgate.Game.Combat;

/// <summary>One hit: damage dealt, HP left, whether it crit and whether it killed.</summary>
public readonly record struct DamageResult(long Damage, int Hp, bool Critical, bool Killed);
