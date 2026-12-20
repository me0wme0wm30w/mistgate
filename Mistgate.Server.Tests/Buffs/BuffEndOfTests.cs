using Mistgate.Config;
using Mistgate.Game.Buffs;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;
namespace Mistgate.Server.Tests.Buffs;

/// <summary>Buff end time: BuffArmorType duration bonus and the BuffTimeAlignType 1 rounding setting.</summary>
public sealed class BuffEndOfTests
{
    [Fact]
    public void DurationBonusExtendsFiniteBuffsOnly()
    {
        var finite = Def(1, time: 10);
        var infinite = Def(1, time: 0);

        var finiteEnd = BuffAttachRules.EndOf(finite, 1, Now, 2.5f, 0, BuffAlignRounding.Before);
        var infiniteEnd = BuffAttachRules.EndOf(infinite, 1, Now, 2.5f, 0, BuffAlignRounding.Before);

        Assert.Equal(Now.AddSeconds(12.5), finiteEnd);
        Assert.Null(infiniteEnd);
    }

    [Fact]
    public void AlignedBuffsEndAtTheResetBeforeOrAfterTheNominalEnd()
    {
        // A seven-day tag; its nominal end is 2026-12-07 12:00, the daily reset is at 05:00.
        var tag = Def(300201, applyType: 2, time: 604800, align: true);

        var endBefore = BuffAttachRules.EndOf(tag, 1, Now, 0, 5, BuffAlignRounding.Before);
        var endAfter = BuffAttachRules.EndOf(tag, 1, Now, 0, 5, BuffAlignRounding.After);

        Assert.Equal(new DateTime(2026, 12, 7, 5, 0, 0, DateTimeKind.Utc), endBefore);
        Assert.Equal(new DateTime(2026, 12, 8, 5, 0, 0, DateTimeKind.Utc), endAfter);
    }

    [Fact]
    public void AnEndExactlyOnTheResetIsKeptEitherWay()
    {
        var tag = Def(1, time: 86400, align: true);

        // The reset hour is 12, the same hour as Now.
        var reset = Now.AddDays(1);

        Assert.Equal(reset, BuffAttachRules.EndOf(tag, 1, Now, 0, 12, BuffAlignRounding.Before));
        Assert.Equal(reset, BuffAttachRules.EndOf(tag, 1, Now, 0, 12, BuffAlignRounding.After));
    }
}
