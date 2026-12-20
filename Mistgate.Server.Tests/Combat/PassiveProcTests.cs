using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// SKILL_PASSIVE CastingCondition 17 / 18: target-HP threshold on attack, chance, cooldown, +DMG ability.
/// </summary>
public sealed class PassiveProcTests
{
    /// <summary>209001: target HP &lt;= 40 %, 15 %, 55 s, ability 21 = 3000 (+30 % DMG), buff 10005001.</summary>
    private static readonly ConditionalPassive AtMost = new(209001, 1, 1, 17, 40, 0, 15, 55, 10005001, [(21, 3000)]);

    private static readonly ConditionalPassive AtLeast = new(209002, 1, 1, 18, 60, 0, 15, 55, 10005002, [(21, 2400)]);

    [Fact]
    public void Conditions_are_typed()
    {
        var unknownCondition = AtMost with { ConditionRaw = 108 };

        Assert.Equal(PassiveCondition.OnAttackTargetHpAtMost, AtMost.Condition);
        Assert.Equal(PassiveCondition.OnAttackTargetHpAtLeast, AtLeast.Condition);
        Assert.Null(unknownCondition.Condition);
    }

    [Theory]
    [InlineData(40, true, false)]
    [InlineData(39, true, false)]
    [InlineData(50, false, false)]
    [InlineData(60, false, true)]
    [InlineData(100, false, true)]
    public void Target_hp_thresholds(long hpPercent, bool atMost, bool atLeast)
    {
        var targetHp = hpPercent * 10;

        Assert.Equal(atMost, PassiveProcs.TargetHpMatches(AtMost, targetHp, 1000));
        Assert.Equal(atLeast, PassiveProcs.TargetHpMatches(AtLeast, targetHp, 1000));
    }

    [Fact]
    public void Proc_rolls_chance_then_respects_the_cooldown()
    {
        var triggers = new PassiveTriggerRegistry();
        var now = new DateTime(2026, 1, 1);

        List<ConditionalPassive> Fire(long characterId, long targetHp, DateTime at, double roll) =>
            triggers.Fire(
                characterId,
                [AtMost],
                passive => PassiveProcs.TargetHpMatches(passive, targetHp, 1000),
                at,
                new FixedRandom(roll));

        // A roll of 20 is not under 15 %: no proc.
        Assert.Empty(Fire(1, 300, now, 0.2));

        // A roll of 10 is under 15 %: it fires.
        Assert.Single(Fire(1, 300, now, 0.1));

        // Still cooling down.
        Assert.Empty(Fire(1, 300, now.AddSeconds(54), 0.0));
        Assert.Single(Fire(1, 300, now.AddSeconds(55), 0.0));

        // The target is above 40 %.
        Assert.Empty(Fire(2, 900, now, 0.0));
    }

    [Fact]
    public void Damage_bonus_reads_ability_21_in_ten_thousandths()
    {
        Assert.Equal(0.30, PassiveProcs.DamageBonus([AtMost]), 6);
    }
}
