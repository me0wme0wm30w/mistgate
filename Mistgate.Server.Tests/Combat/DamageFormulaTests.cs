using Mistgate.Game.Combat;
using Mistgate.Game.Stats;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// DamageFormula pieces against the SYSTEM_DATA constants, with deterministic rolls (FixedRandom: hit, crit, spread).
/// </summary>
public sealed class DamageFormulaTests
{
    private static readonly CombatConstants Constants = CombatConstants.Default;
    private static readonly SkillDamage Normal100 = new(1.0, 0, 0, 0, false);

    private static CharacterStats Stats(params (int Id, long Value)[] stats)
    {
        return new CharacterStats(1, 50, stats.ToDictionary(stat => stat.Id, stat => stat.Value), 0);
    }

    /// <summary>A hit, no crit, middle spread.</summary>
    private static FixedRandom PlainHit() => new(0.5, 0.99, 0.5);

    /// <summary>A hit roll of 0.7, no crit, middle spread.</summary>
    private static FixedRandom PlainHit70() => new(0.7, 0.99, 0.5);

    [Theory]
    // Base_Accuracy 950 per-mille.
    [InlineData(0, 0, 0.95)]
    // Capped at 100 %.
    [InlineData(500, 0, 1.0)]
    // Each 100 rating of difference = 1 %.
    [InlineData(0, 2000, 0.75)]
    // Min_Accuracy 3000 per-10000.
    [InlineData(0, 20000, 0.30)]
    public void Hit_chance_uses_base_and_min_accuracy(long accuracy, long dodge, double expected)
    {
        Assert.Equal(expected, DamageFormula.HitChance(Constants, accuracy, dodge), 6);
    }

    [Fact]
    public void Roll_above_the_hit_chance_misses_with_zero_damage()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 1000));
        var monster = TestMonsters.Template();

        var roll = DamageFormula.PlayerVsMonster(Constants, new FixedRandom(0.96), attacker, 10, Normal100, monster);

        Assert.False(roll.Hit);
        Assert.Equal(0, roll.Damage);
    }

    [Fact]
    public void Hit_without_crit_is_attack_minus_half_defense()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 1000));
        var monster = TestMonsters.Template(pdef: 400);

        var roll = DamageFormula.PlayerVsMonster(Constants, PlainHit(), attacker, 10, Normal100, monster);

        Assert.True(roll.Hit);
        Assert.False(roll.Critical);
        Assert.Equal(800, roll.Damage);
    }

    [Fact]
    public void Crit_multiplies_by_one_and_a_half()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 1000));
        var monster = TestMonsters.Template(pdef: 400);
        var criticalHit = new FixedRandom(0.5, 0.0, 0.5);

        var roll = DamageFormula.PlayerVsMonster(Constants, criticalHit, attacker, 10, Normal100, monster);

        Assert.True(roll.Critical);
        Assert.Equal(1200, roll.Damage);
    }

    [Fact]
    public void Monster_flat_stats_144_145_apply_in_pve()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 1000), (StatusId.MonAttackDamage, 500));
        var monster = TestMonsters.Template(pdef: 400, monDefense: 200);

        var roll = DamageFormula.PlayerVsMonster(Constants, PlainHit(), attacker, 10, Normal100, monster);

        Assert.Equal(1100, roll.Damage);
    }

    [Fact]
    public void No_gear_independent_floor_unless_the_operator_enables_it()
    {
        var monster = TestMonsters.Template(maxHp: 1_000_000);
        var attacker = Stats((StatusId.PhysicalAttack, 100));
        var withFloor = Constants with { MonsterKillFloor = true };

        var plain = DamageFormula.PlayerVsMonster(Constants, PlainHit(), attacker, 10, Normal100, monster);
        var floored = DamageFormula.PlayerVsMonster(withFloor, PlainHit(), attacker, 10, Normal100, monster);

        Assert.Equal(100, plain.Damage);
        Assert.Equal(250_000, floored.Damage);
    }

    [Fact]
    public void Defense_never_takes_a_part_below_Per_Battle_Diff_Min()
    {
        Assert.Equal(300, DamageFormula.Mitigate(Constants, 1000, 10_000), 6);
    }

    [Fact]
    public void Physical_and_spell_parts_use_their_own_attack_and_defense()
    {
        var both = new SkillDamage(1.0, 0, 2.0, 0, true);
        var spellOnly = both with { PhysicalMul = 0 };

        // Physical 1000 - 100/2 = 950, magic 500*2 - 200/2 = 900.
        Assert.Equal(1850, DamageFormula.RawDamage(Constants, both, 1000, 500, 100, 200), 6);
        Assert.Equal(900, DamageFormula.RawDamage(Constants, spellOnly, 1000, 500, 100, 200), 6);
    }

    [Theory]
    // Per_UserToMonster_MaxAmplify 5000.
    [InlineData(DamageContext.UserToMonster, 20000, 1.5)]
    [InlineData(DamageContext.UserToBoss, 20000, 3.0)]
    // Per_UserToBoss_MaxAmplify 30000.
    [InlineData(DamageContext.UserToBoss, 40000, 4.0)]
    // 50000 clamp, then Damage_Amplify_Max 35000.
    [InlineData(DamageContext.MonsterToMonster, 60000, 4.5)]
    // Per_PvP +/-3000.
    [InlineData(DamageContext.PvP, 9000, 1.3)]
    [InlineData(DamageContext.PvP, -9000, 0.7)]
    // Per_MonsterToUser_MinAmplify -3000.
    [InlineData(DamageContext.MonsterToUser, -9000, 0.7)]
    [InlineData(DamageContext.BossToUser, 40000, 4.0)]
    // Never below Per_Buff_Battle_Diff_Min.
    [InlineData(DamageContext.UserToMonster, -30000, 0.25)]
    public void Amplify_is_clamped_per_context(DamageContext context, long amplify, double expected)
    {
        Assert.Equal(expected, DamageFormula.AmplifyMultiplier(Constants, context, amplify), 6);
    }

    [Theory]
    // Base_Critical 50 per-mille.
    [InlineData(0, 0, 0.05)]
    [InlineData(1000, 0, 0.15)]
    // Above Per_Critical_Max 20 % only half counts.
    [InlineData(3000, 0, 0.275)]
    [InlineData(0, 5000, 0.0)]
    public void Crit_chance_has_a_soft_cap(long critical, long avoid, double expected)
    {
        Assert.Equal(expected, DamageFormula.CritChance(Constants, critical, avoid), 6);
    }

    [Fact]
    public void Crit_multiplier_adds_crit_damage_stats_in_ten_thousandths()
    {
        Assert.Equal(1.5, DamageFormula.CritMultiplier(Constants, 0, 0), 6);
        Assert.Equal(1.75, DamageFormula.CritMultiplier(Constants, 3000, 500), 6);
        Assert.Equal(1.0, DamageFormula.CritMultiplier(Constants, 0, 20000), 6);
    }

    [Fact]
    public void Normal_attack_modifier_is_floored_at_Per_NormalAtk_Min()
    {
        Assert.Equal(-2000, DamageFormula.KindAmplify(Constants, false, 0, 0, 0, 5000));
        Assert.Equal(-5000, DamageFormula.KindAmplify(Constants, true, 0, 5000, 0, 0));
    }

    [Fact]
    public void Hits_above_HPOverPer_of_max_hp_are_softened()
    {
        Assert.Equal(1000, DamageFormula.HpSoftCap(Constants, 1000, 10_000), 6);

        // 1500 + 1000 x 20 %.
        Assert.Equal(1700, DamageFormula.HpSoftCap(Constants, 2500, 10_000), 6);
    }

    [Fact]
    public void Monster_hit_on_a_player_uses_the_soft_cap()
    {
        var monster = TestMonsters.Template(patk: 5000);
        var victim = new PlayerCombatProfile(0, 0, 0, 0, 0, 0, 0, 0);

        var roll = DamageFormula.MonsterVsPlayer(Constants, PlainHit(), monster, null, victim, victimMaxHp: 10_000);

        Assert.Equal(1500 + (long)(3500 * 0.2), roll.Damage);
    }

    [Fact]
    public void Monster_misses_when_the_roll_is_above_its_hit_chance()
    {
        var monster = TestMonsters.Template(accuracy: 0);
        var victim = new PlayerCombatProfile(0, 0, Dodge: 2000, 0, 0, 0, 0, 0);

        // The hit chance is 75 %.
        var miss = DamageFormula.MonsterVsPlayer(Constants, new FixedRandom(0.8), monster, null, victim, 10_000);
        var hit = DamageFormula.MonsterVsPlayer(Constants, PlainHit70(), monster, null, victim, 10_000);

        Assert.False(miss.Hit);
        Assert.True(hit.Hit);
    }
}
