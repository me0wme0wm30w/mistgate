using Mistgate.Config;
using Mistgate.Game.Buffs;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;
namespace Mistgate.Server.Tests.Buffs;

/// <summary>Buff durations per level, instant buffs, effect values with level growth and stacks, time left.</summary>
public sealed class BuffDurationAndValueTests
{
    [Fact]
    public void Duration_grows_with_LevelUpBuffTime_above_level_one()
    {
        var buffDef = Def(1, time: 10) with { LevelUpTime = 5 };

        var end = BuffAttachRules.EndOf(buffDef, 3, Now, 0, 0, BuffAlignRounding.Before);

        Assert.Equal(Now.AddSeconds(20), end);
    }

    [Fact]
    public void A_negative_duration_bonus_never_shortens_a_buff()
    {
        var buffDef = Def(1, time: 10);

        var end = BuffAttachRules.EndOf(buffDef, 1, Now, -4, 0, BuffAlignRounding.Before);

        Assert.Equal(Now.AddSeconds(10), end);
    }

    [Fact]
    public void An_instant_buff_without_duration_lasts_one_second()
    {
        var buffDef = Def(1, time: 0, kind: BuffKind.Instant);

        var end = BuffAttachRules.EndOf(buffDef, 1, Now, 0, 0, BuffAlignRounding.Before);

        Assert.Equal(Now.AddSeconds(1), end);
    }

    [Fact]
    public void A_negative_table_duration_counts_as_infinite()
    {
        var buffDef = Def(1, time: -5);

        var end = BuffAttachRules.EndOf(buffDef, 1, Now, 0, 0, BuffAlignRounding.Before);

        Assert.Null(end);
    }

    [Fact]
    public void Effect_value_grows_per_level_and_multiplies_by_stacks()
    {
        var effect = new BuffEffect(BuffIndexType.Status, 20, 100, 10, 0, 0);
        var buff = new ActiveBuff { Def = Def(1, effects: effect), Level = 3, Stacks = 2 };

        Assert.Equal((100 + 2 * 10) * 2, buff.ValueOf(effect));
    }

    [Fact]
    public void Time_left_is_zero_for_infinite_and_ended_buffs()
    {
        var infinite = new ActiveBuff { Def = Def(1, time: 0), EndsAt = null };
        var ended = new ActiveBuff { Def = Def(2), EndsAt = Now.AddSeconds(-3) };
        var running = new ActiveBuff { Def = Def(3), EndsAt = Now.AddSeconds(4) };

        Assert.Equal(0f, infinite.LeftSeconds(Now));
        Assert.Equal(0f, ended.LeftSeconds(Now));
        Assert.Equal(4f, running.LeftSeconds(Now));
    }

    [Theory]
    [InlineData(0, true, false, false)]
    [InlineData(1, false, true, false)]
    [InlineData(2, false, false, true)]
    [InlineData(5, false, false, true)]
    public void ApplyType_decides_buff_debuff_or_unconditional(int applyType, bool buff, bool debuff, bool unconditional)
    {
        var buffDef = Def(1, applyType: applyType);

        Assert.Equal((buff, debuff, unconditional), (buffDef.IsBuff, buffDef.IsDebuff, buffDef.Unconditional));
        Assert.Equal(!unconditional, buffDef.Removable);
    }

    [Fact]
    public void Status_effects_and_passives_count_as_stats_but_states_do_not()
    {
        var withStatus = Def(1, effects: new BuffEffect(BuffIndexType.Status, 20, 100, 0, 0, 0));
        var withPassive = Def(2) with { PassiveIds = [209001] };
        var stateOnly = Def(3, effects: State(BuffEffectId.Stealth));

        Assert.True(withStatus.HasStats);
        Assert.True(withPassive.HasStats);
        Assert.False(stateOnly.HasStats);
    }
}
