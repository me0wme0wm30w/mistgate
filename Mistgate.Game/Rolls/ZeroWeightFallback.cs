namespace Mistgate.Game.Rolls;

/// <summary>What <see cref="WeightedRoll.Index{T}"/> returns when no item has a positive weight.</summary>
public enum ZeroWeightFallback
{
    /// <summary>Nothing (-1).</summary>
    None,

    /// <summary>The first item.</summary>
    First,

    /// <summary>Any item, uniformly.</summary>
    Uniform,
}
