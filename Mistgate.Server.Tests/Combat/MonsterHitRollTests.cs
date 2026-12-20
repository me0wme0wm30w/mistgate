using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// A monster's hit on a player (DamageFormula.MonsterVsPlayer) with deterministic rolls: hit, crit, then spread.
/// The victim's max HP is large so the HP soft cap stays out of the way unless a test is about it.
/// </summary>
public sealed class MonsterHitRollTests
{
    private const int BossGrade = 3;
    private const int LargeMaxHp = 1_000_000;

    private static readonly CombatConstants Constants = CombatConstants.Default;
    private static readonly PlayerCombatProfile NoDefense = new(0, 0, 0, 0, 0, 0, 0, 0);

    /// <summary>A hit, no crit, middle spread.</summary>
    private static FixedRandom PlainHit() => new(0.5, 0.99, 0.5);

    private static DamageRoll Hit(
        MonsterTemplate monster,
        PlayerCombatProfile? victim,
        Random random,
        IReadOnlyDictionary<int, long>? monsterBuffs = null)
    {
        return DamageFormula.MonsterVsPlayer(Constants, random, monster, null, victim, LargeMaxHp, monsterBuffs);
    }

    [Fact]
    public void Player_dodge_against_normal_monsters_works_on_normal_monsters()
    {
        // 95 % - 2000 / 10000 = 75 %: a roll of 0.8 misses.
        var victim = NoDefense with { DodgeVsMonster = 2000 };

        var roll = Hit(TestMonsters.Template(), victim, new FixedRandom(0.8, 0.99, 0.5));

        Assert.False(roll.Hit);
    }

    [Fact]
    public void Player_dodge_against_normal_monsters_does_not_work_on_bosses()
    {
        var victim = NoDefense with { DodgeVsMonster = 2000 };

        var roll = Hit(TestMonsters.Template(grade: BossGrade), victim, new FixedRandom(0.8, 0.99, 0.5));

        Assert.True(roll.Hit);
    }

    [Fact]
    public void Player_physical_defense_takes_half_its_value_off_the_hit()
    {
        var victim = NoDefense with { PhysicalDefense = 400 };

        var roll = Hit(TestMonsters.Template(patk: 1000), victim, PlainHit());

        Assert.Equal(800, roll.Damage);
    }

    [Fact]
    public void Without_a_combat_profile_the_player_has_no_defense()
    {
        var roll = Hit(TestMonsters.Template(patk: 1000), null, PlainHit());

        Assert.Equal(1000, roll.Damage);
    }

    [Fact]
    public void Boss_damage_reduction_counts_against_bosses_only()
    {
        // -2000 amplify: x0.8 against the boss, nothing against a normal monster.
        var victim = NoDefense with { DefBoss = 2000 };

        var fromBoss = Hit(TestMonsters.Template(grade: BossGrade, patk: 1000), victim, PlainHit());
        var fromMonster = Hit(TestMonsters.Template(patk: 1000), victim, PlainHit());

        Assert.Equal(800, fromBoss.Damage);
        Assert.Equal(1000, fromMonster.Damage);
    }

    [Fact]
    public void Monster_attack_ratio_buff_scales_its_attack()
    {
        var buffs = new Dictionary<int, long> { [21] = 5000 };

        var roll = Hit(TestMonsters.Template(patk: 1000), NoDefense, PlainHit(), buffs);

        Assert.Equal(1500, roll.Damage);
    }

    [Fact]
    public void Monster_all_damage_ratio_buff_amplifies_the_hit()
    {
        var buffs = new Dictionary<int, long> { [74] = 5000 };

        var roll = Hit(TestMonsters.Template(patk: 1000), NoDefense, PlainHit(), buffs);

        Assert.Equal(1500, roll.Damage);
    }

    [Fact]
    public void Monster_crit_uses_its_crit_damage_against_the_player_crit_reduction()
    {
        // 1 + 0.5 + (3000 - 1000) / 10000 = 1.7.
        var monster = TestMonsters.Template(patk: 1000) with { CriticalOutcome = 3000 };
        var victim = NoDefense with { DefCriticalOutcome = 1000 };

        var roll = Hit(monster, victim, new FixedRandom(0.5, 0.0, 0.5));

        Assert.True(roll.Critical);
        Assert.Equal(1700, roll.Damage);
    }

    [Fact]
    public void Player_damage_reduction_cannot_push_below_the_monster_to_user_minimum()
    {
        // -9000 is clamped to Per_MonsterToUser_MinAmplify -3000: x0.7.
        var victim = NoDefense with { DefNormalMonster = 5000, DefAll = 4000 };

        var roll = Hit(TestMonsters.Template(patk: 1000), victim, PlainHit());

        Assert.Equal(700, roll.Damage);
    }
}
