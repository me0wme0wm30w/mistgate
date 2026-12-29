using Mistgate.Game.DeadValley;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>DEAD_VALLEY_SCORE point rules of the active score group, as the in-game score guide lists them.</summary>
public sealed class DeadValleyRulesTests
{
    private const int LargeBoss = 1430001;
    private const int SmallBoss = 1410001;
    private const int CintamaniStone = 1440001;
    private const long LegendaryBead = 360000005;
    private const long UncommonBead = 360000001;

    private static readonly DeadValleyRulesRegistry Rules = new(TestServer.Data);

    [GameDataFact]
    public void Bosses_and_stones_score_by_their_size()
    {
        // Skipped when the tables are not populated.
        if (Rules.Info is null) return;

        Assert.Equal(750, Rules.MonsterKill(LargeBoss));
        Assert.Equal(150, Rules.MonsterKill(SmallBoss));
        Assert.Equal(50, Rules.MonsterKill(CintamaniStone));
        Assert.Equal(0, Rules.MonsterKill(999_999_999));
    }

    [GameDataFact]
    public void Beads_score_by_grade_and_a_revival_scores()
    {
        if (Rules.Info is null) return;

        Assert.Equal(125, Rules.Bead(LegendaryBead));
        Assert.Equal(0, Rules.Bead(UncommonBead));
        Assert.Equal(300, Rules.Revival());
    }

    [GameDataFact]
    public void A_player_kill_scores_by_the_victims_class()
    {
        if (Rules.Info is null) return;

        Assert.Equal(450, Rules.PlayerKill(1));
        Assert.Equal(600, Rules.PlayerKill(3));
        Assert.Equal(0, Rules.PlayerKill(99));
    }
}
