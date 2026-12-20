using Mistgate.Domain.Items;
using Mistgate.GameData;

namespace Mistgate.Game.Items;

/// <summary>Re-rolls random option values and tops up items that have too few options.</summary>
internal static class ItemOptionRoller
{
    private const double MinValueFactor = 0.5;
    private const int MinNewValue = 1;
    private const int MaxNewValueExclusive = 21;

    /// <summary>
    /// Keeps the option types, re-rolls values to 50%..150%, then adds new options from <paramref name="pool"/>.
    /// </summary>
    public static List<ItemOption> Roll(InventoryItem item, IReadOnlyList<CsvRow> pool, int minCount)
    {
        var rolled = item.RandomOptions
            .Select(option => new ItemOption
            {
                Type = option.Type,
                Value = Math.Max(1, (int)(option.Value * (MinValueFactor + Random.Shared.NextDouble()))),
            })
            .ToList();

        while (rolled.Count < minCount && pool.Count > 0)
        {
            var candidate = pool[Random.Shared.Next(pool.Count)];
            var type = candidate.Int("AttributeType");

            if (type <= 0 || rolled.Any(option => option.Type == type))
            {
                continue;
            }

            rolled.Add(new ItemOption { Type = type, Value = Random.Shared.Next(MinNewValue, MaxNewValueExclusive) });
        }

        return rolled;
    }
}
