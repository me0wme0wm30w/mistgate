using Mistgate.Game.Rolls;
using Xunit;

namespace Mistgate.Server.Tests.Rolls;

/// <summary>
/// The shared weighted pick: zero-weight fallbacks per caller, non-positive weights never chosen, odds by weight.
/// </summary>
public sealed class WeightedRollTests
{
    [Fact]
    public void Zero_total_weight_uses_the_callers_fallback()
    {
        int[] zeros = [0, 0, 0];

        Assert.Equal(-1, WeightedRoll.Index(zeros, w => w, ZeroWeightFallback.None));
        Assert.Equal(0, WeightedRoll.Index(zeros, w => w, ZeroWeightFallback.First));
        Assert.InRange(WeightedRoll.Index(zeros, w => w, ZeroWeightFallback.Uniform), 0, zeros.Length - 1);
    }

    [Fact]
    public void An_empty_list_has_no_pick()
    {
        int[] none = [];

        Assert.Equal(-1, WeightedRoll.Index(none, w => w, ZeroWeightFallback.First));
        Assert.Equal(-1, WeightedRoll.Index(none, w => w, ZeroWeightFallback.Uniform));
    }

    [Fact]
    public void Zero_and_negative_weights_are_never_chosen()
    {
        int[] weights = [0, 5, -3, 0];

        for (var i = 0; i < 1000; i++)
        {
            Assert.Equal(1, WeightedRoll.Index(weights, w => w, ZeroWeightFallback.None));
        }
    }

    [Fact]
    public void Items_are_chosen_in_proportion_to_their_weight()
    {
        long[] weights = [1, 3];
        const int rolls = 40000;
        var firstPicks = 0;

        for (var i = 0; i < rolls; i++)
        {
            if (WeightedRoll.Index(weights, w => w, ZeroWeightFallback.None) == 0)
            {
                firstPicks++;
            }
        }

        Assert.InRange(firstPicks / (double)rolls, 0.23, 0.27);
    }
}
