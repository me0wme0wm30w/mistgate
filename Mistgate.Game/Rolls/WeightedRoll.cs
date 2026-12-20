namespace Mistgate.Game.Rolls;

/// <summary>
/// Weighted random choice, the one implementation behind every table-rate pick: item n is chosen with probability
/// weight(n) / total. Negative weights count as 0.
/// </summary>
public static class WeightedRoll
{
    /// <summary>
    /// Index of the chosen item; when the total weight is 0, the <paramref name="fallback"/> applies (-1 for
    /// <see cref="ZeroWeightFallback.None"/> or an empty list). <paramref name="random"/> is the random source (the
    /// shared one when null).
    /// </summary>
    public static int Index<T>(
        IReadOnlyList<T> items,
        Func<T, long> weight,
        ZeroWeightFallback fallback,
        Random? random = null)
    {
        var source = random ?? Random.Shared;

        long total = 0;
        foreach (var item in items)
        {
            total += Math.Max(0, weight(item));
        }

        if (total <= 0)
        {
            return Fallback(items.Count, fallback, source);
        }

        var roll = source.NextInt64(total);
        for (var n = 0; n < items.Count; n++)
        {
            var itemWeight = Math.Max(0, weight(items[n]));
            if (roll < itemWeight)
            {
                return n;
            }

            roll -= itemWeight;
        }

        return items.Count - 1;
    }

    private static int Fallback(int count, ZeroWeightFallback fallback, Random source)
    {
        if (count == 0)
        {
            return -1;
        }

        return fallback switch
        {
            ZeroWeightFallback.First => 0,
            ZeroWeightFallback.Uniform => source.Next(count),
            _ => -1,
        };
    }
}
