using Mistgate.Game.DeadValley;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>The kill notice worded for each reader, and taking lost bead levels off the stat buffs.</summary>
public sealed class DeadValleyKillFeedTests
{
    private static DeadValleyFighter Fighter(long characterId, int team) => new()
    {
        CharacterId = characterId,
        Team = team,
        Name = $"P{characterId}",
    };

    [Fact]
    public void Each_reader_gets_the_notice_worded_for_its_side()
    {
        var killer = Fighter(1, 1);
        var victim = Fighter(2, 2);

        var forKiller = DeadValleyKillFeed.For(killer, killer, victim);
        var forKillerAlly = DeadValleyKillFeed.For(Fighter(3, 1), killer, victim);
        var forVictim = DeadValleyKillFeed.For(victim, killer, victim);
        var forVictimAlly = DeadValleyKillFeed.For(Fighter(4, 2), killer, victim);
        var forOther = DeadValleyKillFeed.For(Fighter(5, 3), killer, victim);

        Assert.Equal(DeadValleyKillFeed.YouDefeated, forKiller.MessageStringId);
        Assert.Equal(["P2"], forKiller.MessageArg);

        Assert.Equal(DeadValleyKillFeed.AllyDefeated, forKillerAlly.MessageStringId);
        Assert.Equal(["P1", "P2"], forKillerAlly.MessageArg);

        Assert.Equal(DeadValleyKillFeed.AllyKilled, forVictim.MessageStringId);
        Assert.Equal(["P2", "P1"], forVictim.MessageArg);
        Assert.Equal(DeadValleyKillFeed.AllyKilled, forVictimAlly.MessageStringId);

        Assert.Equal(DeadValleyKillFeed.OtherDefeated, forOther.MessageStringId);
        Assert.Equal(["P1", "P2"], forOther.MessageArg);
    }

    [Fact]
    public void Lost_levels_come_off_the_stat_buffs_without_going_below_zero()
    {
        var levels = new Dictionary<int, int> { [10] = 2, [20] = 5, [30] = 0 };

        var taken = DeadValleyBeadRulesRegistry.TakeLevels(levels, 4);

        Assert.Equal(4, taken.Values.Sum());
        Assert.All(taken, entry => Assert.InRange(entry.Value, 1, levels[entry.Key]));
        Assert.DoesNotContain(30, taken.Keys);

        Assert.Equal(7, DeadValleyBeadRulesRegistry.TakeLevels(levels, 50).Values.Sum());
    }
}
