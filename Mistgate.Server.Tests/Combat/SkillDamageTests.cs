using Mistgate.Game.Combat;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>Physical / spell split by DamageType (1 physical, 2 magic, 3 both) for SKILL and SKILL_ATTACK
/// rows.</summary>
public sealed class SkillDamageTests
{
    [Theory]
    // Physical row: the spell part is dropped.
    [InlineData(1, true, true, true, false)]
    // Magic row: the physical part is dropped.
    [InlineData(2, true, true, false, true)]
    // Both.
    [InlineData(3, true, true, true, true)]
    [InlineData(0, true, true, true, true)]
    // DamageType 1 with only the spell columns (Sorcerer SKILL rows).
    [InlineData(1, false, true, false, true)]
    [InlineData(2, true, false, true, false)]
    public void Select_by_damage_type(int type, bool phys, bool magic, bool keepPhys, bool keepMagic)
    {
        var physicalMul = phys ? 1.5 : 0;
        var magicMul = magic ? 2.0 : 0;

        var damage = SkillDamage.Select(type, physicalMul, 0, magicMul, 0, true);

        Assert.Equal(keepPhys, damage.HasPhysical);
        Assert.Equal(keepMagic, damage.HasMagic);
    }

    [GameDataFact]
    public void Skill_rows_split_MulDamage_and_MulDamage_1_with_level_growth()
    {
        var skill = TestServer.Data.Table("SKILL");

        // MulDamage 68 %.
        var warrior = SkillDamage.FromSkill(skill.Find("SkillId", 10010), 1);

        // MulDamage_1 56 %.
        var sorcerer = SkillDamage.FromSkill(skill.Find("SkillId", 20010), 1);

        // 250 % + 5 % per level.
        var leveled = SkillDamage.FromSkill(skill.Find("SkillId", 1102), 3);

        Assert.Equal(0.68, warrior.PhysicalMul, 6);
        Assert.False(warrior.HasMagic);

        // SkillType 0 is a normal attack.
        Assert.False(warrior.IsSkill);

        Assert.Equal(0.56, sorcerer.MagicMul, 6);
        Assert.False(sorcerer.HasPhysical);

        Assert.Equal(2.60, leveled.PhysicalMul, 6);
        Assert.True(leveled.IsSkill);
    }

    [GameDataFact]
    public void Attack_rows_use_MagicDamage_for_the_spell_part()
    {
        var attacks = TestServer.Data.Table("SKILL_ATTACK").Rows;
        var magicRow = attacks.First(row =>
            row.Int("DamageType") == 2 && row.Int("MagicDamage") > 0 && row.Int("MulDamage") == 0);

        var damage = SkillDamage.FromAttack(magicRow, true);

        Assert.Equal(magicRow.Int("MagicDamage") / 10000.0, damage.MagicMul, 6);
        Assert.False(damage.HasPhysical);
    }

    [Fact]
    public void Empty_rows_fall_back_to_the_higher_attack()
    {
        var damage = DamageFormula.RawDamage(CombatConstants.Default, SkillDamage.None, 1000, 200, 100, 0);

        Assert.Equal(950, damage, 6);
    }
}
