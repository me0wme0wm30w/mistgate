using Mistgate.Game.Combat;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>Edge cases of the DamageFormula building blocks (empty parts, floors, caps and buff modifiers).</summary>
public sealed class DamageFormulaEdgeTests
{
    private static readonly CombatConstants Constants = CombatConstants.Default;

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void An_empty_attack_part_deals_nothing(double part)
    {
        Assert.Equal(0, DamageFormula.Mitigate(Constants, part, 0), 6);
    }

    [Fact]
    public void Flat_monster_damage_adds_to_the_raw_damage()
    {
        Assert.Equal(1200, DamageFormula.Flat(Constants, 1000, 200), 6);
    }

    [Fact]
    public void Flat_monster_defense_never_takes_more_than_Per_Battle_Diff_Min_allows()
    {
        Assert.Equal(300, DamageFormula.Flat(Constants, 1000, -5000), 6);
    }

    [Fact]
    public void Hp_soft_cap_is_skipped_for_a_victim_without_max_hp()
    {
        Assert.Equal(5000, DamageFormula.HpSoftCap(Constants, 5000, 0), 6);
    }

    [Fact]
    public void Crit_chance_never_exceeds_certainty()
    {
        Assert.Equal(1.0, DamageFormula.CritChance(Constants, 100_000, 0), 6);
    }

    [Fact]
    public void Monster_stat_without_buffs_is_unchanged()
    {
        Assert.Equal(400, DamageFormula.Mod(400, null, 24, 25));
        Assert.Equal(400, DamageFormula.Mod(400, new Dictionary<int, long>(), 24, 25));
    }

    [Fact]
    public void Monster_stat_debuffs_never_push_it_below_zero()
    {
        var buffs = new Dictionary<int, long> { [24] = -1000 };

        Assert.Equal(0, DamageFormula.Mod(400, buffs, 24, 25));
    }

    [Fact]
    public void Skill_amplify_ignores_the_normal_attack_minimum()
    {
        // A skill takes 44 - 45 as is, even far below Per_NormalAtk_Min.
        Assert.Equal(-8000, DamageFormula.KindAmplify(Constants, true, 0, 8000, 0, 0));
    }

    [Fact]
    public void Magic_attack_higher_than_physical_drives_an_empty_row()
    {
        // 2000 - 400 / 2 = 1800 against magic defense; the physical defense is ignored.
        var damage = DamageFormula.RawDamage(Constants, SkillDamage.None, 500, 2000, 100_000, 400);

        Assert.Equal(1800, damage, 6);
    }

    [Fact]
    public void Flat_skill_damage_is_added_before_defense()
    {
        // 1000 x 1.0 + 300 - 400 / 2 = 1100.
        var skill = new SkillDamage(1.0, 300, 0, 0, true);

        Assert.Equal(1100, DamageFormula.RawDamage(Constants, skill, 1000, 0, 400, 0), 6);
    }
}
