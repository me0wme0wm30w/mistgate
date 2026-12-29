using Mistgate.GameData.Quests;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// QuestDef row arithmetic: the cumulative count stored per quest maps to a row, the row's start and its end.
/// The quest here has rows of 1, 3 and 2 (cumulative ends 1, 4 and 6).
/// </summary>
public sealed class QuestDefRowTests
{
    private static readonly QuestDef ThreeRows = Quest(
        Row(QuestMissionType.MoveTo, count: 1),
        Row(QuestMissionType.MonsterKill, count: 3),
        Row(QuestMissionType.ScriptPlay, count: 2));

    private static QuestMission Row(QuestMissionType type, int count, int target = 0)
    {
        return new QuestMission(type, target, count, 0, 0, 0, 0, 0);
    }

    private static QuestDef Quest(params QuestMission[] rows)
    {
        return new QuestDef(1, 1, rows[0].MissionType, 0, rows, 0, 0, 0, 0, 0, [], QuestTable.MainQuestType);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    [InlineData(5, 2)]
    public void The_cumulative_count_names_the_current_row(int count, int row)
    {
        Assert.Equal(row, ThreeRows.RowAt(count));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(100)]
    public void A_fully_counted_quest_stays_on_its_last_row(int count)
    {
        Assert.Equal(2, ThreeRows.RowAt(count));
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(1, 1, 4)]
    [InlineData(2, 4, 6)]
    public void Each_row_starts_where_the_previous_one_ends(int row, int start, int end)
    {
        Assert.Equal(start, ThreeRows.RowStart(row));
        Assert.Equal(end, ThreeRows.RowEnd(row));
    }

    [Fact]
    public void The_required_count_is_the_sum_of_all_rows()
    {
        Assert.Equal(6, ThreeRows.RequiredCount);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void Only_the_final_row_and_beyond_count_as_last(int row, bool isLast)
    {
        Assert.Equal(isLast, ThreeRows.IsLastRow(row));
    }

    [Fact]
    public void The_mission_at_a_count_is_the_row_being_worked_on()
    {
        Assert.Equal(QuestMissionType.MonsterKill, ThreeRows.MissionAt(2).Type);
    }

    [Theory]
    [InlineData(QuestMissionType.MonsterKill, MissionKind.ServerCounted)]
    [InlineData(QuestMissionType.MonsterGroupKill, MissionKind.ServerCounted)]
    [InlineData(QuestMissionType.QuestItemGetFromMonster, MissionKind.ServerCounted)]
    [InlineData(QuestMissionType.TalkNPCFind, MissionKind.ClientDriven)]
    [InlineData(QuestMissionType.PhaseQuestComplete, MissionKind.ClientDriven)]
    public void Kill_quests_are_counted_by_the_server_and_the_rest_by_the_client(
        QuestMissionType type,
        MissionKind kind)
    {
        Assert.Equal(kind, Quest(Row(type, 1)).Kind);
    }

    [GameDataFact]
    public void The_story_chain_continues_with_the_next_step_and_side_quests_have_none()
    {
        var sideQuest = TestServer.Quests.ById.Values.FirstOrDefault(quest => quest.QuestType == QuestTable.SubQuestType);

        // Skipped when the tables are not populated.
        if (TestServer.Quests.Get(StoryQuests.MoveThenPhase) is null || sideQuest is null) return;

        Assert.Equal(StoryQuests.AfterMoveThenPhase, TestServer.Quests.Next(StoryQuests.MoveThenPhase)?.QuestId);
        Assert.Null(TestServer.Quests.Next(sideQuest.QuestId));
    }

    [Theory]
    [InlineData("(X=-4100.5,Y=8080.0,Z=12.0)", -4100.5f, 8080f, 12f)]
    [InlineData("(x=1, y=2, z=3)", 1f, 2f, 3f)]
    [InlineData("(X=5.0)", 5f, 0f, 0f)]
    [InlineData("", 0f, 0f, 0f)]
    public void Coordinates_parse_either_case_and_default_to_zero(string text, float x, float y, float z)
    {
        Assert.Equal((x, y, z), QuestTable.Coordinate(text));
    }
}
