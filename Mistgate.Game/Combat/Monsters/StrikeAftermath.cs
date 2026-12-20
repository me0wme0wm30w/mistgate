using Mistgate.Game.Stats;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// What a monster strike leaves to do once the monster lock is released: the SKILL_ATTACK buffs of the attack (on the
/// monster or on the struck player), the struck player's defensive passives that fired, and the monster's death when the
/// damage the player reflected killed it.
/// </summary>
public sealed class StrikeAftermath
{
    public List<(AoiKey Target, int BuffId)> Buffs { get; } = [];

    public PlayerEntity? Victim { get; set; }

    public List<ConditionalPassive> VictimProcs { get; } = [];

    /// <summary>The character whose reflected damage killed the monster (0 = it lives).</summary>
    public long MonsterKilledBy { get; set; }
}
