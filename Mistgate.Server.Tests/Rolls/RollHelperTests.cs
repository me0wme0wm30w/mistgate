using Mistgate.Game.Items;
using Mistgate.Game.Rewards;
using Mistgate.Game.Rolls;
using Xunit;

namespace Mistgate.Server.Tests.Rolls;

/// <summary>
/// The roll helpers built on WeightedRoll (each with its own zero-weight fallback), the per-100000 rate roll and the
/// per-class reward id pick.
/// </summary>
public sealed class RollHelperTests
{
    private const int Rolls = 2000;

    [Fact]
    public void An_item_pick_with_no_weight_takes_the_first_entry()
    {
        int[] weights = [0, 0, 0];

        Assert.Equal(0, ItemOpsService.Pick(weights, weight => weight));
    }

    [Fact]
    public void A_reward_pick_with_no_weight_still_picks_one_of_the_entries()
    {
        string[] entries = ["a", "b", "c"];

        var picked = RewardService.Pick(entries, _ => 0);

        Assert.Contains(picked, entries);
    }

    [Fact]
    public void A_reward_pick_from_nothing_is_null()
    {
        Assert.Null(RewardService.Pick(Array.Empty<string>(), _ => 1));
    }

    [Fact]
    public void All_negative_weights_count_as_no_weight()
    {
        int[] weights = [-1, -5];

        Assert.Equal(-1, WeightedRoll.Index(weights, weight => weight, ZeroWeightFallback.None));
    }

    [Fact]
    public void A_single_weighted_entry_is_always_picked()
    {
        long[] weights = [0, 0, 7];

        for (var i = 0; i < Rolls; i++)
        {
            Assert.Equal(2, WeightedRoll.Index(weights, weight => weight, ZeroWeightFallback.First));
        }
    }

    [Theory]
    [InlineData(100_000)]
    [InlineData(250_000)]
    public void A_rate_at_or_above_100000_always_succeeds(int rate)
    {
        for (var i = 0; i < Rolls; i++)
        {
            Assert.True(ItemOpsService.Roll(rate));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void A_rate_of_zero_or_less_never_succeeds(int rate)
    {
        for (var i = 0; i < Rolls; i++)
        {
            Assert.False(ItemOpsService.Roll(rate));
        }
    }

    [Theory]
    [InlineData("(11,22,33)", 2, 22)]
    [InlineData("(11,22,33)", 9, 11)]
    [InlineData("(11,22,33)", 0, 11)]
    [InlineData("44", 3, 44)]
    [InlineData("( 5 , 6 )", 2, 6)]
    [InlineData("", 1, 0)]
    [InlineData("(x,y)", 1, 0)]
    public void Per_class_reward_ids_pick_the_class_entry_or_fall_back_to_the_first(string raw, int classId, int id)
    {
        Assert.Equal(id, ItemOpsService.ForClass(raw, classId));
    }
}
