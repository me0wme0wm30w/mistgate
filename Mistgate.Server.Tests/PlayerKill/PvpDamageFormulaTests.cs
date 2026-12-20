using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Pvp;
using Mistgate.Game.Stats;
using Mistgate.Server.Tests.Combat;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>Player -> player damage: the PvP amplify clamp and the PvP attack / defense statuses.</summary>
public sealed class PvpDamageFormulaTests
{
    private static readonly CombatConstants Constants = CombatConstants.Default;

    private static CharacterStats Stats(params (int Id, long Value)[] values) =>
        new(1, 50, values.ToDictionary(value => value.Id, value => value.Value), 0);

    private static long Roll(CharacterStats attacker, CharacterStats victim)
    {
        // hit, no crit, middle of the spread
        var random = new FixedRandom(0.0, 0.99, 0.5);

        var roll = PvpDamageFormula.PlayerVsPlayer(
            Constants,
            random,
            attacker,
            10,
            SkillDamage.None,
            victim,
            1_000_000,
            PvpTargetTraits.None);

        return roll.Damage;
    }

    [Fact]
    public void Pvp_damage_reduction_lowers_the_hit_and_pvp_damage_raises_it()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 10_000));
        var plain = Roll(attacker, Stats());

        Assert.True(Roll(attacker, Stats((StatusId.DefPvpDamage, 2000))) < plain);
        Assert.True(Roll(Stats((StatusId.PhysicalAttack, 10_000), (StatusId.AtkPvpDamage, 2000)), Stats()) > plain);
    }

    [Fact]
    public void Pvp_amplify_is_clamped_to_the_pvp_range()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 10_000), (StatusId.AtkPvpDamage, 90_000));
        var capped = Roll(attacker, Stats());
        var atCap = Roll(Stats((StatusId.PhysicalAttack, 10_000), (StatusId.AtkPvpDamage, Constants.PvpMax)), Stats());

        Assert.Equal(atCap, capped);
    }

    [Fact]
    public void Defense_mitigates_and_a_miss_deals_nothing()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 10_000));

        Assert.True(Roll(attacker, Stats((StatusId.PhysicalDefense, 5000))) < Roll(attacker, Stats()));

        var miss = PvpDamageFormula.PlayerVsPlayer(
            Constants,
            new FixedRandom(0.9999),
            attacker,
            10,
            SkillDamage.None,
            Stats((StatusId.Dodge, 100_000)),
            1000,
            PvpTargetTraits.None);

        Assert.False(miss.Hit);
    }
}
