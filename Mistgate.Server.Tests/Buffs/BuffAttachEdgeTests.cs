using Mistgate.Game.Buffs;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;
namespace Mistgate.Server.Tests.Buffs;

/// <summary>Attach rules around expiry, stack caps, detachBuffID and the attach-time removal states.</summary>
public sealed class BuffAttachEdgeTests
{
    [Fact]
    public void An_expired_stacking_buff_comes_back_as_a_fresh_single_stack()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, maxStacks: 3);
        Put(holder, buffDef);
        Put(holder, buffDef);

        var result = Put(holder, buffDef, now: Now.AddSeconds(11));

        Assert.Equal(BuffAttachOutcome.Attached, result.Outcome);
        Assert.Equal(1, result.Buff!.Stacks);
        Assert.Equal(Now.AddSeconds(21), result.Buff.EndsAt);
    }

    [Fact]
    public void A_buff_ending_exactly_now_counts_as_expired()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, updateRule: 1);
        Put(holder, buffDef);

        var result = Put(holder, buffDef, now: Now.AddSeconds(10));

        Assert.Equal(BuffAttachOutcome.Attached, result.Outcome);
    }

    [Fact]
    public void Stacks_never_go_past_BuffOverlap()
    {
        var holder = new BuffHolder();
        var buffDef = Def(1, maxStacks: 3);

        for (var i = 0; i < 6; i++)
        {
            Put(holder, buffDef);
        }

        Assert.Equal(3, holder.Buffs[1].Stacks);
    }

    [Fact]
    public void A_refused_attach_leaves_the_holder_untouched()
    {
        var holder = new BuffHolder();
        Put(holder, Def(1, applyType: 2, effects: State(BuffEffectId.ImmuneDebuff)));

        var result = Put(holder, Def(2, applyType: 1));

        Assert.False(result.Applied);
        Assert.Null(result.Buff);
        Assert.Equal([1], holder.Buffs.Keys);
    }

    [Fact]
    public void A_buff_listing_itself_in_detachBuffID_is_not_removed_by_its_own_attach()
    {
        var holder = new BuffHolder();
        var removed = new List<ActiveBuff>();

        Put(holder, Def(1, detach: [1]), removed: removed);

        Assert.Empty(removed);
        Assert.True(holder.Buffs.ContainsKey(1));
    }

    [Fact]
    public void A_timer_refresh_does_not_run_detachBuffID_again()
    {
        var holder = new BuffHolder();
        var detacher = Def(1, detach: [2]);
        Put(holder, detacher);
        Put(holder, Def(2));
        var removed = new List<ActiveBuff>();

        var result = Put(holder, detacher, now: Now.AddSeconds(1), removed: removed);

        Assert.Equal(BuffAttachOutcome.Refreshed, result.Outcome);
        Assert.Empty(removed);
        Assert.True(holder.Buffs.ContainsKey(2));
    }

    [Fact]
    public void A_dispel_buff_never_dispels_itself()
    {
        var holder = new BuffHolder();

        var result = Put(holder, Def(1, applyType: 0, effects: State(BuffEffectId.Dispel)));

        Assert.Equal(BuffAttachOutcome.Attached, result.Outcome);
        Assert.True(holder.Buffs.ContainsKey(1));
    }

    [Fact]
    public void State_4048_removes_the_buffs_carrying_the_named_state()
    {
        var holder = new BuffHolder();
        Put(holder, Def(10, applyType: 2, effects: State(BuffEffectId.Stealth)));
        Put(holder, Def(11, effects: State(BuffEffectId.SuperArmor)));
        var removed = new List<ActiveBuff>();

        Put(holder, Def(1, effects: State(BuffEffectId.RemoveState, BuffEffectId.Stealth)), removed: removed);

        Assert.Equal([10], removed.Select(buff => buff.Id));
        Assert.True(holder.Buffs.ContainsKey(11));
    }

    [Fact]
    public void State_4048_without_a_value_removes_nothing()
    {
        var holder = new BuffHolder();
        Put(holder, Def(10, effects: State(BuffEffectId.Stealth)));
        var removed = new List<ActiveBuff>();

        Put(holder, Def(1, effects: State(BuffEffectId.RemoveState)), removed: removed);

        Assert.Empty(removed);
    }

    [Fact]
    public void A_new_stack_runs_the_cleanse_state_again()
    {
        var holder = new BuffHolder();
        var cleanser = Def(1, maxStacks: 2, effects: State(BuffEffectId.ImmuneDebuff));
        Put(holder, cleanser);
        var removed = new List<ActiveBuff>();

        // A debuff put in directly, as when restored from the database.
        holder.Buffs[2] = new ActiveBuff { Def = Def(2, applyType: 1), EndsAt = Now.AddSeconds(10) };

        var result = Put(holder, cleanser, now: Now.AddSeconds(1), removed: removed);

        Assert.Equal(BuffAttachOutcome.Stacked, result.Outcome);
        Assert.Equal([2], removed.Select(buff => buff.Id));
    }
}
