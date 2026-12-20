using System.Collections.Concurrent;
using Mistgate.GameData;

namespace Mistgate.Game.Costs;

/// <summary>
/// Material requirements in the data tables name an ITEM.UseId (several item ids, e.g. bound/unbound variants, share
/// one use id). This maps use id -> item ids, built once from the ITEM table.
/// </summary>
public sealed class ItemUseRegistry(GameTables data)
{
    private readonly Lazy<Dictionary<int, int[]>> _byUse = new(() => BuildUseIndex(data));

    private readonly ConcurrentDictionary<int, int[]> _resolved = new();

    /// <summary>Item ids that satisfy a material use id (the id itself when it is a plain item id).</summary>
    public int[] ItemsFor(int useId) => _resolved.GetOrAdd(useId, Resolve);

    private int[] Resolve(int useId)
    {
        return _byUse.Value.TryGetValue(useId, out var items)
            ? items.Append(useId).Distinct().ToArray()
            : [useId];
    }

    private static Dictionary<int, int[]> BuildUseIndex(GameTables data)
    {
        return data.Table("ITEM").Rows
            .Select(row => (Use: row.Int("UseId"), Item: row.Int("ItemId")))
            .Where(entry => entry.Use > 0 && entry.Item > 0)
            .GroupBy(entry => entry.Use)
            .ToDictionary(group => group.Key, group => group.Select(entry => entry.Item).Distinct().ToArray());
    }
}
