namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// A Random whose draws are given in advance as fractions of the range (0 = the lowest value, 0.99 = near the top),
/// one per draw, the last repeating: every roll of a test lands where the test says.
/// </summary>
public sealed class ScriptedRandom(params double[] fractions) : Random
{
    private int _next;

    /// <summary>How many draws were taken.</summary>
    public int Draws => _next;

    public override double NextDouble() => NextFraction();

    public override int Next(int maxValue) => (int)Scale(0, maxValue);

    public override int Next(int minValue, int maxValue) => (int)Scale(minValue, maxValue);

    public override long NextInt64(long maxValue) => Scale(0, maxValue);

    public override long NextInt64(long minValue, long maxValue) => Scale(minValue, maxValue);

    protected override double Sample() => NextFraction();

    private long Scale(long minValue, long maxValue)
    {
        if (maxValue <= minValue)
        {
            return minValue;
        }

        var span = maxValue - minValue;
        var offset = (long)(NextFraction() * span);

        return minValue + Math.Clamp(offset, 0, span - 1);
    }

    private double NextFraction() => fractions[Math.Min(_next++, fractions.Length - 1)];
}
