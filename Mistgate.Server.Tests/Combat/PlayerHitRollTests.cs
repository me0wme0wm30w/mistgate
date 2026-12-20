using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Stats;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// A player's hit on a monster (DamageFormula.PlayerVsMonster) with deterministic rolls: hit, crit, then spread.
/// </summary>
public sealed class PlayerHitRollTests
{
    private const int BossGrade = 3;

    private static readonly CombatConstants Constants = CombatConstants.Default;
    private static readonly SkillDamage Normal100 = new(1.0, 0, 0, 0, false);

    private static CharacterStats Stats(params (int Id, long Value)[] stats)
    {
        return new CharacterStats(1, 50, stats.ToDictionary(stat => stat.Id, stat => stat.Value), 0);
    }

    private static DamageRoll Hit(
        CharacterStats? attacker,
        MonsterTemplate monster,
        Random random,
        IReadOnlyDictionary<int, long>? monsterBuffs = null,
        int fallbackAttack = 10)
    {
        return DamageFormula.PlayerVsMonster(
            Constants,
            random,
            attacker,
            fallbackAttack,
            Normal100,
            monster,
            monsterBuffs);
    }

    /// <summary>A hit, no crit, then the given spread roll.</summary>
    private static FixedRandom HitWithSpread(double spread) => new(0.5, 0.99, spread);

    [Theory]
    [InlineData(0.0, 900)]
    [InlineData(0.5, 1000)]
    [InlineData(1.0, 1100)]
    public void Damage_spreads_ten_percent_either_way(double spreadRoll, long expected)
    {
        var attacker = Stats((StatusId.PhysicalAttack, 1000));

        var roll = Hit(attacker, TestMonsters.Template(), HitWithSpread(spreadRoll));

        Assert.Equal(expected, roll.Damage);
    }

    [Fact]
    public void Accuracy_against_normal_monsters_helps_against_normal_monsters()
    {
        // 95 % + (1000 - 2000) / 10000 = 85 %: a roll of 0.8 hits.
        var attacker = Stats((StatusId.PhysicalAttack, 1000), (StatusId.AccuracyVsNormalMonster, 1000));
        var monster = TestMonsters.Template(dodge: 2000);

        var roll = Hit(attacker, monster, new FixedRandom(0.8, 0.99, 0.5));

        Assert.True(roll.Hit);
    }

    [Fact]
    public void Accuracy_against_normal_monsters_does_not_help_against_bosses()
    {
        // 95 % - 2000 / 10000 = 75 %: a roll of 0.8 misses.
        var attacker = Stats((StatusId.PhysicalAttack, 1000), (StatusId.AccuracyVsNormalMonster, 1000));
        var boss = TestMonsters.Template(grade: BossGrade, dodge: 2000);

        var roll = Hit(attacker, boss, new FixedRandom(0.8, 0.99, 0.5));

        Assert.False(roll.Hit);
    }

    [Fact]
    public void Monster_damage_amplify_counts_against_normal_monsters_only()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 1000), (StatusId.AtkNormalMonDamage, 5000));

        var onMonster = Hit(attacker, TestMonsters.Template(), HitWithSpread(0.5));
        var onBoss = Hit(attacker, TestMonsters.Template(grade: BossGrade), HitWithSpread(0.5));

        Assert.Equal(1500, onMonster.Damage);
        Assert.Equal(1000, onBoss.Damage);
    }

    [Fact]
    public void Boss_damage_amplify_is_clamped_by_the_user_to_boss_maximum()
    {
        // 40000 is clamped to Per_UserToBoss_MaxAmplify 30000: x4.
        var attacker = Stats((StatusId.PhysicalAttack, 1000), (StatusId.AtkBossDamage, 40000));

        var roll = Hit(attacker, TestMonsters.Template(grade: BossGrade), HitWithSpread(0.5));

        Assert.Equal(4000, roll.Damage);
    }

    [Fact]
    public void Monster_defense_buffs_add_then_scale_its_defense()
    {
        // (400 + 200) x 1.5 = 900 defense; 1000 - 900 / 2 = 550.
        var attacker = Stats((StatusId.PhysicalAttack, 1000));
        var monster = TestMonsters.Template(pdef: 400);
        var buffs = new Dictionary<int, long> { [24] = 200, [25] = 5000 };

        var roll = Hit(attacker, monster, HitWithSpread(0.5), buffs);

        Assert.Equal(550, roll.Damage);
    }

    [Fact]
    public void Monster_all_damage_reduction_ratio_buff_scales_the_hit_down()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 1000));
        var buffs = new Dictionary<int, long> { [75] = 2000 };

        var roll = Hit(attacker, TestMonsters.Template(), HitWithSpread(0.5), buffs);

        Assert.Equal(800, roll.Damage);
    }

    [Fact]
    public void Without_stats_the_level_fallback_attack_is_used()
    {
        var roll = Hit(null, TestMonsters.Template(), HitWithSpread(0.5), fallbackAttack: 500);

        Assert.True(roll.Hit);
        Assert.Equal(500, roll.Damage);
    }

    [Fact]
    public void A_hit_always_deals_at_least_one_damage()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 0));

        var roll = Hit(attacker, TestMonsters.Template(pdef: 100_000), HitWithSpread(0.5));

        Assert.True(roll.Hit);
        Assert.Equal(1, roll.Damage);
    }

    [Fact]
    public void Monster_critical_evasion_lowers_the_crit_chance()
    {
        // Crit chance 5 % + 1000 / 10000 = 15 %, but only 5 % against 1000 critical evasion: a roll of 0.06.
        var attacker = Stats((StatusId.PhysicalAttack, 1000), (StatusId.Critical, 1000));
        var evasive = TestMonsters.Template(avoidCritical: 1000);

        var plain = Hit(attacker, TestMonsters.Template(), new FixedRandom(0.5, 0.06, 0.5));
        var avoided = Hit(attacker, evasive, new FixedRandom(0.5, 0.06, 0.5));

        Assert.True(plain.Critical);
        Assert.False(avoided.Critical);
    }

    [Fact]
    public void Crit_damage_reduction_of_the_monster_lowers_the_crit_multiplier()
    {
        // 1 + 0.5 + (2000 - 1000) / 10000 = 1.6.
        var attacker = Stats((StatusId.PhysicalAttack, 1000), (StatusId.CriticalOutcome, 2000));
        var monster = TestMonsters.Template() with { DefCriticalOutcome = 1000 };

        var roll = Hit(attacker, monster, new FixedRandom(0.5, 0.0, 0.5));

        Assert.True(roll.Critical);
        Assert.Equal(1600, roll.Damage);
    }
}
