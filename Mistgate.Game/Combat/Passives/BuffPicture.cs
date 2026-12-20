using Mistgate.Game.Buffs;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// The buffs one side of a fight carries as triggered passives read them: stacks per buff id and the buff categories
/// (BUFF.BuffArmorType: 2 debilitation, 3 silence / curse, 4 blind, 5 shield, 6 immortal) present.
/// </summary>
public sealed record BuffPicture(IReadOnlyDictionary<int, int> Stacks, IReadOnlySet<int> Categories)
{
    public static BuffPicture Empty { get; } = new(new Dictionary<int, int>(), new HashSet<int>());

    public static BuffPicture Of(IEnumerable<ActiveBuff> buffs)
    {
        var list = buffs.ToList();
        var stacks = list
            .GroupBy(buff => buff.Id)
            .ToDictionary(group => group.Key, group => group.Max(buff => Math.Max(1, buff.Stacks)));
        var categories = list.Select(buff => buff.Def.ArmorType).Where(category => category > 0).ToHashSet();

        return new BuffPicture(stacks, categories);
    }

    /// <summary>Buff ids carried once each (no categories known).</summary>
    public static BuffPicture OfIds(IEnumerable<int> buffIds) =>
        new(buffIds.Distinct().ToDictionary(buffId => buffId, _ => 1), new HashSet<int>());

    public bool Has(int buffId) => Stacks.ContainsKey(buffId);

    public int StacksOf(int buffId) => Stacks.GetValueOrDefault(buffId);

    public IReadOnlyCollection<int> Ids => Stacks.Keys.ToList();
}
