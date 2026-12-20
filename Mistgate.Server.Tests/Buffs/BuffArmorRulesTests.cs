using Mistgate.Game.Buffs;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;
namespace Mistgate.Server.Tests.Buffs;

/// <summary>Probability gate and BuffArmorType stat modifiers (hit chance and duration).</summary>
public sealed class BuffArmorRulesTests
{
    private static readonly Dictionary<int, long> None = new();

    [Theory]
    [InlineData(600, 600, true)]
    [InlineData(600, 601, false)]
    [InlineData(1000, 1000, true)]
    [InlineData(0, 0, true)]
    public void DebuffRollsPerMille(int chance, int roll, bool hits)
    {
        var debuff = Def(1, applyType: 1, probability: chance);

        Assert.Equal(hits, BuffArmorRules.Hits(debuff, chance, roll));
    }

    [Fact]
    public void NegativeChanceIsRefusedAndAboveThousandAlwaysHits()
    {
        var debuff = Def(1, applyType: 1);

        Assert.False(BuffArmorRules.Hits(debuff, -1, 0));
        Assert.True(BuffArmorRules.Hits(debuff, 1001, 1000));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void OnlyDebuffsRoll(int applyType)
    {
        var buffDef = Def(1, applyType: applyType, probability: 100);

        var chance = BuffArmorRules.Chance(buffDef, None, None, false);

        Assert.True(BuffArmorRules.Hits(buffDef, chance, 1000));
        Assert.True(BuffArmorRules.Hits(buffDef, -50, 1000));
    }

    [Fact]
    public void SmiteUsesStats137And138()
    {
        var buffDef = Def(1, applyType: 1, armorType: BuffArmorRules.Smite, probability: 500);
        var caster = new Dictionary<int, long> { [137] = 200 };
        var target = new Dictionary<int, long> { [138] = 50 };

        var chance = BuffArmorRules.Chance(buffDef, caster, target, false);

        Assert.Equal(500 + 200 - 50, chance);
    }

    [Fact]
    public void DebilitationAddsThePvpOrPveStats()
    {
        var buffDef = Def(1, applyType: 1, armorType: BuffArmorRules.Debilitation, probability: 500);
        var caster = new Dictionary<int, long> { [50] = 100, [123] = 10, [131] = 20 };
        var target = new Dictionary<int, long> { [51] = 30, [124] = 1, [132] = 2 };

        Assert.Equal(500 + 110 - 31, BuffArmorRules.Chance(buffDef, caster, target, pvp: true));
        Assert.Equal(500 + 120 - 32, BuffArmorRules.Chance(buffDef, caster, target, pvp: false));
    }

    [Fact]
    public void CurseAddsThePvpOrPveStats()
    {
        var buffDef = Def(1, applyType: 1, armorType: BuffArmorRules.Curse, probability: 500);
        var caster = new Dictionary<int, long> { [52] = 100, [125] = 10, [133] = 20 };
        var target = new Dictionary<int, long> { [53] = 30, [126] = 1, [134] = 2 };

        Assert.Equal(500 + 110 - 31, BuffArmorRules.Chance(buffDef, caster, target, pvp: true));
        Assert.Equal(500 + 120 - 32, BuffArmorRules.Chance(buffDef, caster, target, pvp: false));
    }

    [Fact]
    public void ResistCanPushTheChanceBelowZero()
    {
        var buffDef = Def(1, applyType: 1, armorType: BuffArmorRules.Debilitation, probability: 100);
        var target = new Dictionary<int, long> { [51] = 300 };

        var chance = BuffArmorRules.Chance(buffDef, None, target, false);

        Assert.Equal(-200, chance);
        Assert.False(BuffArmorRules.Hits(buffDef, chance, 0));
    }

    [Theory]
    [InlineData(BuffArmorRules.Debilitation, 2.5f)]
    [InlineData(BuffArmorRules.Curse, 4f)]
    [InlineData(BuffArmorRules.Smite, 0f)]
    [InlineData(0, 0f)]
    public void DurationBoostStats154And155(int armorType, float seconds)
    {
        var caster = new Dictionary<int, long> { [154] = 2500, [155] = 4000 };
        var debuff = Def(1, applyType: 1, armorType: armorType);

        Assert.Equal(seconds, BuffArmorRules.DurationBonusSeconds(debuff, caster));
    }
}
