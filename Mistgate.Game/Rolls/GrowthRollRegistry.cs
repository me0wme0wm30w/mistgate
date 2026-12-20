namespace Mistgate.Game.Rolls;

/// <summary>
/// The random source of item growth attempts (Altar of Sublimation, special enhancement). Rates are out of
/// <see cref="RateScale"/>, the unit of the growth tables. <see cref="Random"/> can be replaced to make every outcome
/// fixed (tests).
/// </summary>
public sealed class GrowthRollRegistry
{
    /// <summary>The growth tables give their rates out of this many.</summary>
    public const int RateScale = 100000;

    public Random Random { get; set; } = Random.Shared;

    /// <summary>A number in [0, <see cref="RateScale"/>): one roll against stacked rate bands.</summary>
    public long Roll() => Random.NextInt64(RateScale);

    /// <summary>True with probability <paramref name="rate"/> / <see cref="RateScale"/>.</summary>
    public bool Chance(long rate) => rate >= RateScale || (rate > 0 && Roll() < rate);

    /// <summary>A whole number from <paramref name="min"/> to <paramref name="max"/>, both included.</summary>
    public int Between(int min, int max) => max <= min ? min : Random.Next(min, max + 1);

    /// <summary>Weighted pick (<see cref="WeightedRoll"/>); -1 when nothing has weight.</summary>
    public int Pick<T>(IReadOnlyList<T> items, Func<T, long> weight) =>
        WeightedRoll.Index(items, weight, ZeroWeightFallback.None, Random);
}
