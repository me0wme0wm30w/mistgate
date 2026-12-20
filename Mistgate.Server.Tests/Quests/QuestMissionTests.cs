using Mistgate.GameData.Quests;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// Which kills count for a quest row (QuestMission.KillMatches) and the arrival radius of position and warp rows.
/// </summary>
public sealed class QuestMissionTests
{
    private const int Monster = 100001066;
    private const int Group = 77;
    private const int Grade = 3;
    private const int Stage = 100004020;
    private const int OtherStage = 100004010;

    private static QuestMission Row(QuestMissionType type, int target = 0, int stageId = 0, int radius = 0)
    {
        return new QuestMission(type, target, 1, stageId, 0, 0, 0, radius);
    }

    [Theory]
    [InlineData(Monster, true)]
    [InlineData(Monster + 1, false)]
    public void A_kill_row_counts_its_target_monster_only(int killed, bool counts)
    {
        var row = Row(QuestMissionType.MonsterKill, target: Monster);

        Assert.Equal(counts, row.KillMatches(killed, Group, 1, Stage));
    }

    [Fact]
    public void A_kill_row_without_a_target_counts_any_monster()
    {
        var row = Row(QuestMissionType.MonsterKill);

        Assert.True(row.KillMatches(Monster + 5, Group, 1, Stage));
    }

    [Theory]
    [InlineData(Group, true)]
    [InlineData(Group + 1, false)]
    public void A_group_kill_row_counts_by_monster_group_not_by_id(int group, bool counts)
    {
        var row = Row(QuestMissionType.MonsterGroupKill, target: Group);

        Assert.Equal(counts, row.KillMatches(Group, group, 1, Stage));
    }

    [Theory]
    [InlineData(Grade, Stage, true)]
    [InlineData(Grade + 1, Stage, false)]
    [InlineData(Grade, OtherStage, false)]
    public void A_grade_kill_row_needs_the_grade_on_its_stage(int grade, int stageId, bool counts)
    {
        var row = Row(QuestMissionType.MonsterGradeKill, target: Grade, stageId: Stage);

        Assert.Equal(counts, row.KillMatches(Monster, Group, grade, stageId));
    }

    [Theory]
    [InlineData(Stage, true)]
    [InlineData(OtherStage, false)]
    [InlineData(0, true)]
    public void A_stage_kill_row_counts_any_monster_on_its_stage(int stageId, bool counts)
    {
        var row = Row(QuestMissionType.StageMonsterKill, stageId: Stage);

        Assert.Equal(counts, row.KillMatches(Monster, Group, 1, stageId));
    }

    [Theory]
    [InlineData(QuestMissionType.TalkNPCFind)]
    [InlineData(QuestMissionType.MoveTo)]
    [InlineData(QuestMissionType.GatheringAllObject)]
    public void Rows_that_are_not_kill_rows_never_count_kills(QuestMissionType type)
    {
        var row = Row(type);

        Assert.False(row.KillMatches(Monster, Group, Grade, Stage));
    }

    [Theory]
    [InlineData(QuestMissionType.MoveTo, 0, 300f)]
    [InlineData(QuestMissionType.MoveTo, 200, 200f)]
    [InlineData(QuestMissionType.Warp, 90, 2000f)]
    public void Arrival_radius_is_parameter_2_with_a_default_and_twenty_metres_for_warps(
        QuestMissionType type,
        int radius,
        float expected)
    {
        Assert.Equal(expected, Row(type, radius: radius).ArrivalRadius);
    }

    [Fact]
    public void A_warp_row_faces_parameter_2_and_other_rows_face_nothing()
    {
        Assert.Equal(90f, Row(QuestMissionType.Warp, radius: 90).WarpYaw);
        Assert.Equal(0f, Row(QuestMissionType.MoveTo, radius: 90).WarpYaw);
    }
}
