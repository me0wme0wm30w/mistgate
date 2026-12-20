using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Plunder;
using Mistgate.Game.World;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>Battle bookkeeping: guild scores, the plunder total, fighter scores and the MVP pick.</summary>
public sealed class GuildWarBattleScoreTests
{
    private const long Defender = 10;
    private const long FirstAttacker = 20;
    private const long SecondAttacker = 30;

    private static GuildWarBattle Battle()
    {
        var battle = new GuildWarBattle
        {
            Id = 1,
            Kind = GuildWarKind.Plunder,
            SiteId = 3010,
            Round = 1,
            StageId = 3010,
            Zone = new Zone(1, 3010),
        };
        battle.Guilds[Defender] = GuildWarRules.CampDefense;
        battle.Guilds[FirstAttacker] = GuildWarRules.CampOffense;

        return battle;
    }

    [Fact]
    public void Guild_scores_add_up_per_guild()
    {
        var battle = Battle();

        battle.AddScore(FirstAttacker, 40);
        battle.AddScore(FirstAttacker, 2);

        Assert.Equal(42, battle.GuildScore[FirstAttacker]);
    }

    [Fact]
    public void Scores_without_a_guild_or_points_are_not_recorded()
    {
        var battle = Battle();

        battle.AddScore(0, 40);
        battle.AddScore(FirstAttacker, 0);

        Assert.Empty(battle.GuildScore);
    }

    [Fact]
    public void The_plunder_total_counts_every_attacker_but_never_the_defender()
    {
        var battle = Battle();
        battle.AddScore(FirstAttacker, 100);
        battle.AddScore(SecondAttacker, 50);
        battle.AddScore(Defender, 999);

        var total = PlunderWarService.PlunderedOf(battle);

        Assert.Equal(150, total);
    }

    [Fact]
    public void A_fighter_first_scores_when_its_first_point_lands()
    {
        var fighter = new GuildWarUserScore { CharacterId = 1, Name = "A" };

        fighter.Add(0, 0, 0, now: 100);
        fighter.Add(1, 0, 0, now: 200);
        fighter.Add(0, 50, 0, now: 300);

        Assert.Equal(200, fighter.FirstScoreAt);
        Assert.Equal(51u, fighter.Total);
    }

    [Fact]
    public void A_fighter_keeps_the_camp_of_its_guild()
    {
        var battle = Battle();

        var fighter = battle.User(1, "A", FirstAttacker);

        Assert.Equal(GuildWarRules.CampOffense, fighter.Camp);
        Assert.Same(fighter, battle.User(1, "A", FirstAttacker));
    }

    [Fact]
    public void The_mvp_has_the_most_points_and_ties_go_to_the_earliest_scorer()
    {
        var battle = Battle();
        battle.User(1, "Late", FirstAttacker).Add(5, 0, 0, now: 200);
        battle.User(2, "Early", FirstAttacker).Add(5, 0, 0, now: 100);
        battle.User(3, "Low", FirstAttacker).Add(1, 0, 0, now: 50);

        var mvp = battle.Mvp();

        Assert.Equal("Early", mvp?.Name);
    }

    [Fact]
    public void The_mvp_of_a_guild_is_picked_among_its_own_fighters_with_points()
    {
        var battle = Battle();
        battle.User(1, "Attacker", FirstAttacker).Add(9, 0, 0, now: 100);
        battle.User(2, "Idle defender", Defender);

        Assert.Equal("Attacker", battle.Mvp(FirstAttacker)?.Name);
        Assert.Null(battle.Mvp(Defender));
    }
}
