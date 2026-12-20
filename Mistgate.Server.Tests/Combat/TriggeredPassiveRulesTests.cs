using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// Which hit each SKILL_PASSIVE casting condition reacts to (attacking and defending side), and the abilities a fired
/// passive adds to the triggering hit.
/// </summary>
public sealed class TriggeredPassiveRulesTests
{
    private static readonly AttackTrigger PlainHit = new(false, false, 1000, 1000, 100, []);

    private static ConditionalPassive Passive(PassiveCondition condition, int value1 = 0, params (int Type, long Value)[] abilities)
    {
        return new ConditionalPassive(1, 1, 1, (int)condition, value1, 0, 100, 0, 0, abilities);
    }

    [Fact]
    public void Crit_and_bash_passives_need_a_crit_and_a_bash()
    {
        var onCrit = Passive(PassiveCondition.OnCritAttack);
        var onBash = Passive(PassiveCondition.OnBashAttack);

        Assert.False(PassiveProcs.MatchesAttack(onCrit, PlainHit));
        Assert.True(PassiveProcs.MatchesAttack(onCrit, PlainHit with { Critical = true }));
        Assert.False(PassiveProcs.MatchesAttack(onBash, PlainHit with { Critical = true }));
        Assert.True(PassiveProcs.MatchesAttack(onBash, PlainHit with { Bash = true }));
    }

    [Fact]
    public void Plain_attack_and_monster_attack_passives_react_to_every_landed_hit()
    {
        Assert.True(PassiveProcs.MatchesAttack(Passive(PassiveCondition.OnAttack), PlainHit));
        Assert.True(PassiveProcs.MatchesAttack(Passive(PassiveCondition.OnAttackMonster, 1), PlainHit));
    }

    [Fact]
    public void Player_versus_player_and_kill_passives_never_fire_on_a_monster_hit()
    {
        Assert.False(PassiveProcs.MatchesAttack(Passive(PassiveCondition.OnAttackCharacter), PlainHit));
        Assert.False(PassiveProcs.MatchesAttack(Passive(PassiveCondition.OnKill), PlainHit));
    }

    [Fact]
    public void Target_buff_passive_needs_its_buff_on_the_target()
    {
        var whenDazed = Passive(PassiveCondition.OnAttackTargetBuff, 10010);

        Assert.False(PassiveProcs.MatchesAttack(whenDazed, PlainHit with { TargetBuffIds = [20020] }));
        Assert.True(PassiveProcs.MatchesAttack(whenDazed, PlainHit with { TargetBuffIds = [20020, 10010] }));
    }

    [Theory]
    [InlineData(999, false)]
    [InlineData(1000, true)]
    [InlineData(1500, true)]
    public void Ranged_passive_needs_the_distance_of_condition_value_1(float distance, bool fires)
    {
        var ranged = Passive(PassiveCondition.OnRangedAttack, 1000);

        Assert.Equal(fires, PassiveProcs.MatchesAttack(ranged, PlainHit with { Distance = distance }));
    }

    [Fact]
    public void Defensive_passives_react_to_hits_crits_evades_low_hp_and_big_hits()
    {
        var hit = new DefenseTrigger(true, false, 50, 900, 1000);
        var evaded = new DefenseTrigger(false, false, 0, 1000, 1000);

        Assert.True(PassiveProcs.MatchesDefense(Passive(PassiveCondition.OnHit), hit));
        Assert.False(PassiveProcs.MatchesDefense(Passive(PassiveCondition.OnHit), evaded));
        Assert.True(PassiveProcs.MatchesDefense(Passive(PassiveCondition.OnEvade), evaded));
        Assert.False(PassiveProcs.MatchesDefense(Passive(PassiveCondition.OnEvade), hit));
        Assert.False(PassiveProcs.MatchesDefense(Passive(PassiveCondition.OnCritHit), hit));
        Assert.True(PassiveProcs.MatchesDefense(Passive(PassiveCondition.OnCritHit), hit with { Critical = true }));
    }

    [Theory]
    [InlineData(310, false)]
    [InlineData(300, true)]
    [InlineData(120, true)]
    public void Low_hp_passive_fires_when_the_hit_leaves_the_owner_at_or_below_the_threshold(long hpAfter, bool fires)
    {
        var lowHp = Passive(PassiveCondition.OnHitSelfHpAtMost, 30);

        Assert.Equal(fires, PassiveProcs.MatchesDefense(lowHp, new DefenseTrigger(true, false, 10, hpAfter, 1000)));
    }

    [Theory]
    [InlineData(99, false)]
    [InlineData(100, true)]
    public void Big_hit_passive_needs_a_hit_of_condition_value_1_percent_of_max_hp(long damage, bool fires)
    {
        var bigHit = Passive(PassiveCondition.OnBigHit, 10);

        Assert.Equal(fires, PassiveProcs.MatchesDefense(bigHit, new DefenseTrigger(true, false, damage, 500, 1000)));
    }

    [Fact]
    public void Abilities_read_in_ten_thousandths()
    {
        IReadOnlyList<ConditionalPassive> fired =
        [
            Passive(PassiveCondition.OnAttack, 0, (21, 3000)),
            Passive(PassiveCondition.OnRangedAttack, 1000, (38, 200)),
            Passive(PassiveCondition.OnCritAttack, 0, (59, 10000)),
            Passive(PassiveCondition.OnAttackTargetBuff, 10010, (57, 1500)),
            Passive(PassiveCondition.OnBashHeal, 0, (29, 5000)),
        ];

        Assert.Equal(0.32, PassiveProcs.DamageBonus(fired), 6);
        Assert.Equal(1.0, PassiveProcs.CriticalBonus(fired), 6);
        Assert.Equal(1500, PassiveProcs.BashAmplify(fired));
        Assert.Equal(0.5, PassiveProcs.LifeSteal(fired), 6);
    }

    [Fact]
    public void Bash_multiplier_adds_base_smite_and_bash_damage_up_to_the_cap()
    {
        var constants = CombatConstants.Default;

        Assert.Equal(1.5, DamageFormula.BashMultiplier(constants, 0), 6);
        Assert.Equal(1.65, DamageFormula.BashMultiplier(constants, 1500), 6);
        Assert.Equal(1 + constants.SmiteAmplifyMax / 10000.0, DamageFormula.BashMultiplier(constants, 1_000_000), 6);
    }
}
