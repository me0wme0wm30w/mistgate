using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Game.DeadValley;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>Teams, team ranking and the MVP pick of one battle.</summary>
public sealed class DeadValleyBattleTests
{
    private static PlayerEntity Player(long characterId) => new()
    {
        Session = new Session(new MemoryStream(), "Test", "test", new PacketCipherKey(new byte[16]), NullLogger.Instance),
        CharacterId = characterId,
        ZoneUid = 1,
        Name = $"P{characterId}",
    };

    [Fact]
    public void Arrivals_spread_over_the_teams_and_a_returning_fighter_keeps_its_team()
    {
        var battle = new DeadValleyBattle(1, 3);

        var teams = Enumerable.Range(1, 4).Select(id => battle.Join(Player(id)).Team).ToList();

        Assert.Equal([1, 2, 3, 1], teams);
        Assert.Equal(2, battle.Join(Player(2)).Team);
        Assert.Equal(4, battle.Fighters.Count);
    }

    [Fact]
    public void Teams_rank_by_the_sum_of_their_members_scores()
    {
        var battle = new DeadValleyBattle(1, 2);
        battle.Join(Player(1)).Score = 300;
        battle.Join(Player(2)).Score = 500;
        battle.Join(Player(3)).Score = 400;

        Assert.Equal(700, battle.TeamScore(1));
        Assert.Equal(1, battle.TeamRank(1));
        Assert.Equal(2, battle.TeamRank(2));
        Assert.Equal([1, 2], battle.TeamRanks().Select(rank => rank.PartyHeaderType));
    }

    [Fact]
    public void The_mvp_is_the_best_scorer_of_the_winning_team()
    {
        var battle = new DeadValleyBattle(1, 2);
        battle.Join(Player(1)).Score = 300;
        battle.Join(Player(2)).Score = 500;
        battle.Join(Player(3)).Score = 400;

        Assert.Equal(3, battle.Mvp(1)?.CharacterId);
        Assert.Equal(2, battle.Mvp(2)?.CharacterId);
    }

    [Fact]
    public void Nobody_is_mvp_before_any_point()
    {
        var battle = new DeadValleyBattle(1, 2);
        battle.Join(Player(1));

        Assert.Null(battle.Mvp(1));
    }

    [Fact]
    public void Results_rank_members_inside_their_team()
    {
        var battle = new DeadValleyBattle(1, 1);
        battle.Join(Player(1)).Score = 100;
        battle.Join(Player(2)).Score = 200;

        var team = Assert.Single(battle.Results(2));

        Assert.Equal(300, team.TeamScore);
        Assert.Equal(["P2", "P1"], team.PlayerResultList.Select(player => player.NickName));
        Assert.True(team.PlayerResultList[0].IsMvp);
    }
}
