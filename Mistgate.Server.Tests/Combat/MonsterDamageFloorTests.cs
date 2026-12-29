using Mistgate.Config;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Stats;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// The operator's monster damage floor (ServerConfig.Developer.MonsterDamageFloor): MaxHP / (4 + 2 x (grade - 1)) per hit,
/// grade capped at 7, crits included; it only ever raises a hit.
/// </summary>
public sealed class MonsterDamageFloorTests
{
    private static readonly CombatConstants WithFloor = CombatConstants.Default with { MonsterKillFloor = true };
    private static readonly SkillDamage Normal100 = new(1.0, 0, 0, 0, false);

    private static CharacterStats Attack(long physicalAttack)
    {
        return new CharacterStats(1, 50, new Dictionary<int, long> { [StatusId.PhysicalAttack] = physicalAttack }, 0);
    }

    private static DamageRoll Hit(CombatConstants constants, long attack, MonsterTemplate monster, Random random)
    {
        return DamageFormula.PlayerVsMonster(constants, random, Attack(attack), 10, Normal100, monster);
    }

    [Theory]
    [InlineData(1, 400_000)]
    [InlineData(2, 266_666)]
    [InlineData(3, 200_000)]
    [InlineData(7, 100_000)]
    [InlineData(10, 100_000)]
    public void The_floor_shrinks_with_the_monster_grade(int grade, long expected)
    {
        var monster = TestMonsters.Template(grade: grade, maxHp: 1_600_000);

        var roll = Hit(WithFloor, 1, monster, new FixedRandom(0.5, 0.99, 0.5));

        Assert.Equal(expected, roll.Damage);
    }

    [Fact]
    public void The_floor_never_lowers_a_hit_that_is_already_bigger()
    {
        var monster = TestMonsters.Template(maxHp: 1000);

        var roll = Hit(WithFloor, 5000, monster, new FixedRandom(0.5, 0.99, 0.5));

        Assert.Equal(5000, roll.Damage);
    }

    [Fact]
    public void A_crit_multiplies_the_floor_too()
    {
        var monster = TestMonsters.Template(maxHp: 1_000_000);

        var roll = Hit(WithFloor, 1, monster, new FixedRandom(0.5, 0.0, 0.5));

        Assert.True(roll.Critical);
        Assert.Equal(375_000, roll.Damage);
    }

    [Fact]
    public void A_miss_stays_a_miss_with_the_floor_on()
    {
        var monster = TestMonsters.Template(maxHp: 1_000_000);

        var roll = Hit(WithFloor, 1, monster, new FixedRandom(0.99));

        Assert.False(roll.Hit);
        Assert.Equal(0, roll.Damage);
    }

    [GameDataFact]
    public void The_floor_is_off_unless_the_operator_turns_it_on()
    {
        var official = new CombatConstantsRegistry(TestServer.Data, new ServerConfig()).Current;
        var monster = TestMonsters.Template(maxHp: 1_000_000);

        var roll = Hit(official, 100, monster, new FixedRandom(0.5, 0.99, 0.5));

        Assert.Equal(100, roll.Damage);
    }
}
