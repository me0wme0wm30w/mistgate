using Mistgate.Game.Combat.Passives;

namespace Mistgate.Game.Combat;

/// <summary>
/// What the attacker's passives may read about one target of an attack: its buffs (stacks, categories), its 1-based place
/// in the attack's target list (0 = unknown) and the crowd control type holding it (0 = none).
/// </summary>
public sealed record TargetFacts(BuffPicture Buffs, int Index, int Control)
{
    public static TargetFacts Of(IEnumerable<int> buffIds) => new(BuffPicture.OfIds(buffIds), 0, 0);
}
