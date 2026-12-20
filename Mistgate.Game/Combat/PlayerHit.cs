
using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat;

/// <summary>
/// A player's hit on a monster: the damage roll (passive and bash bonuses included), the on-attack passives it fired and
/// whether it was a bash.
/// </summary>
public sealed record PlayerHit(DamageRoll Roll, IReadOnlyList<ConditionalPassive> Procs, bool Bash = false);
