using Mistgate.Config;
using Mistgate.Game.PlayerKill;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// Who may hit whom by PK_MODE (1 Peaceful, 2 Lawful, 3 Hostile, 4 Carnage), PK_GRADE and the STAGE PK columns.
/// </summary>
public sealed class PvpRulesTests
{
    private const int Peaceful = 1, Lawful = 2, Hostile = 3, Carnage = 4;

    private static readonly PvpRulesRegistry Rules = new(TestServer.Data, new SafeAreaRegistry(TestServer.Data, new ServerConfig()));

    private static readonly PvpRelation Stranger = new();

    private static PvpHitKind Decide(int mode, PvpRelation relation, bool tendency = true) =>
        Rules.Decide(Rules.Mode(mode)!, relation, tendency);

    [GameDataFact]
    public void Peaceful_players_do_not_attack_strangers_but_may_hit_hostile_guilds()
    {
        Assert.Equal(PvpHitKind.Denied, Decide(Peaceful, Stranger));
        Assert.Equal(PvpHitKind.Free, Decide(Peaceful, Stranger with { EnemyGuild = true }));
    }

    [GameDataFact]
    public void Hostile_players_attack_strangers_as_aggressors_but_spare_guild_allies_and_friends()
    {
        Assert.Equal(PvpHitKind.Aggression, Decide(Hostile, Stranger));
        Assert.Equal(PvpHitKind.Denied, Decide(Hostile, Stranger with { SameGuild = true }));
        Assert.Equal(PvpHitKind.Denied, Decide(Hostile, Stranger with { AlliedGuild = true }));
        Assert.Equal(PvpHitKind.Denied, Decide(Hostile, Stranger with { Friend = true }));
    }

    [GameDataFact]
    public void Carnage_attacks_the_own_guild_but_never_the_party()
    {
        Assert.Equal(PvpHitKind.Aggression, Decide(Carnage, Stranger with { SameGuild = true }));
        Assert.Equal(PvpHitKind.Denied, Decide(Carnage, Stranger with { SameParty = true }));
    }

    [GameDataFact]
    public void Lawful_players_hunt_chaotic_players_and_aggressors_freely_and_leave_the_rest_alone()
    {
        Assert.Equal(PvpHitKind.Denied, Decide(Lawful, Stranger));
        Assert.Equal(PvpHitKind.Free, Decide(Lawful, Stranger with { TargetGrade = 4 }));
        Assert.Equal(PvpHitKind.Free, Decide(Lawful, Stranger with { TargetAggressor = true }));
    }

    [GameDataFact]
    public void A_stage_without_alignment_makes_an_attack_on_a_stranger_free()
    {
        Assert.Equal(PvpHitKind.Free, Decide(Hostile, Stranger, tendency: false));
    }

    [GameDataFact]
    public void A_player_under_pk_protection_cannot_be_the_target_of_an_aggression()
    {
        var protectedTarget = Stranger with { TargetProtected = true };

        Assert.Equal(PvpHitKind.Denied, Decide(Carnage, protectedTarget));
        Assert.Equal(PvpHitKind.Free, Decide(Carnage, protectedTarget with { TargetGrade = 5 }));
    }

    [GameDataFact]
    public void Grades_follow_the_alignment_point_ranges_and_points_stay_inside_them()
    {
        Assert.Equal(PvpRulesRegistry.NeutralGrade, Rules.GradeOf(0));
        Assert.Equal(1, Rules.GradeOf(5500));
        Assert.Equal(3, Rules.GradeOf(-1000));
        Assert.Equal(5, Rules.GradeOf(-50000));
        Assert.True(Rules.IsChaotic(3));
        Assert.False(Rules.IsChaotic(2));
        Assert.Equal(Rules.MaxPoints, Rules.ClampPoints(1_000_000));
    }

    [GameDataFact]
    public void Stage_columns_switch_pvp_and_alignment()
    {
        var field = Rules.Stage(300330);
        Assert.True(field.Allows(nonPkWorld: false));
        Assert.True(field.Tendency);

        Assert.False(Rules.Stage(1001).Allows(nonPkWorld: false));
        Assert.False(Rules.Stage(-1).Allows(nonPkWorld: false));
    }
}
