using Mistgate.Game.Buffs;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;
namespace Mistgate.Server.Tests.Buffs;

/// <summary>UpdateRule / BuffOverlap re-apply matrix.</summary>
public sealed class BuffUpdateRuleTests
{
    private static readonly DateTime Later = Now.AddSeconds(4);

    [Fact]
    public void UpdateRule1IgnoresAReapplyWhileActive()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, updateRule: 1, maxStacks: 5);
        var first = Put(holder, buffDef).Buff!;

        var result = Put(holder, buffDef, level: 3, now: Later);

        Assert.Equal(BuffAttachOutcome.Ignored, result.Outcome);
        Assert.False(result.Applied);
        Assert.Equal((1, 1, Now.AddSeconds(10)), (first.Stacks, first.Level, first.EndsAt!.Value));
    }

    [Fact]
    public void UpdateRule1AttachesAgainOnceExpired()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, updateRule: 1);
        Put(holder, buffDef);

        var result = Put(holder, buffDef, now: Now.AddSeconds(11));

        Assert.Equal(BuffAttachOutcome.Attached, result.Outcome);
    }

    [Fact]
    public void StackingAddsOneTakesTheLevelAndResetsTheTimer()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, maxStacks: 3);
        Put(holder, buffDef, attackId: 1);

        var result = Put(holder, buffDef, level: 2, now: Later, attackId: 9);

        Assert.Equal(BuffAttachOutcome.Stacked, result.Outcome);
        Assert.True(result.Grew);
        Assert.Equal((2, 2, 9u), (result.Buff!.Stacks, result.Buff.Level, result.Buff.AttackId));

        // Reset to the full duration, not extended.
        Assert.Equal(Later.AddSeconds(10), result.Buff.EndsAt);
    }

    [Fact]
    public void AtMaxStacksOnlyAFiniteTimerResetsAndTheLevelIsKept()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, maxStacks: 2);
        Put(holder, buffDef, attackId: 1);
        Put(holder, buffDef, attackId: 1);

        var result = Put(holder, buffDef, level: 5, now: Later, attackId: 9);

        Assert.Equal(BuffAttachOutcome.Refreshed, result.Outcome);

        // No BUFF_OVERLAPCALL.
        Assert.False(result.Grew);
        Assert.Equal((2, 1, 1u), (result.Buff!.Stacks, result.Buff.Level, result.Buff.AttackId));
        Assert.Equal(Later.AddSeconds(10), result.Buff.EndsAt);
    }

    [Fact]
    public void AtMaxStacksAnInfiniteBuffIsANoOp()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, maxStacks: 1, time: 0);
        Assert.True(Put(holder, buffDef).Buff!.Infinite);

        var result = Put(holder, buffDef, now: Later);

        Assert.Equal(BuffAttachOutcome.Ignored, result.Outcome);
        Assert.False(result.Applied);
    }

    [Fact]
    public void WithoutOverlapTheSameLevelResetsAFiniteTimer()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1);
        Put(holder, buffDef, level: 2, attackId: 1);

        var result = Put(holder, buffDef, level: 2, now: Later, attackId: 9);

        Assert.Equal(BuffAttachOutcome.Refreshed, result.Outcome);
        var buff = result.Buff!;
        Assert.Equal((1, 2, 9u, Later.AddSeconds(10)), (buff.Stacks, buff.Level, buff.AttackId, buff.EndsAt!.Value));
    }

    [Fact]
    public void WithoutOverlapTheSameLevelOfAnInfiniteBuffIsANoOp()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, time: 0);
        Put(holder, buffDef);

        var result = Put(holder, buffDef, now: Later);

        Assert.Equal(BuffAttachOutcome.Ignored, result.Outcome);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(1)]
    public void WithoutOverlapAnotherLevelReplaces(int newLevel)
    {
        var holder = new BuffHolder();
        var buffDef = Def(1);
        var old = Put(holder, buffDef, level: 2).Buff!;
        var removed = new List<ActiveBuff>();

        var result = Put(holder, buffDef, level: newLevel, now: Later, removed: removed);

        Assert.Equal(BuffAttachOutcome.Replaced, result.Outcome);
        Assert.Same(old, Assert.Single(removed));
        Assert.NotSame(old, result.Buff);
        Assert.Equal((1, newLevel), (result.Buff!.Stacks, result.Buff.Level));
        Assert.Same(result.Buff, holder.Buffs[1]);
    }

    [Fact]
    public void InstantBuffsAlwaysApplyAgain()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, updateRule: 1, kind: BuffKind.Instant);
        Put(holder, buffDef);

        var result = Put(holder, buffDef, now: Now.AddMilliseconds(100));

        Assert.Equal(BuffAttachOutcome.Attached, result.Outcome);
    }
}
