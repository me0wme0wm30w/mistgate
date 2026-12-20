namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// A Random whose NextDouble returns the given values in turn (the last one repeats): deterministic rolls.
/// </summary>
public sealed class FixedRandom(params double[] values) : Random
{
    private int _next;

    protected override double Sample() => values[Math.Min(_next++, values.Length - 1)];

    public override double NextDouble() => Sample();
}
