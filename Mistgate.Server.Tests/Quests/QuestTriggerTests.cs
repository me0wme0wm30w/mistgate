using Mistgate.Domain.Quests;
using Mistgate.Game.Quests;
using Mistgate.GameData.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// Game events and client reports that complete the current row of a one-row story quest: level, gather, quest
/// action, tracker and the finish of another quest. Each test picks a real quest of the needed row type and is
/// skipped when the tables hold none.
/// </summary>
public sealed class QuestTriggerTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static QuestDef? OneRowQuest(Func<QuestMission, bool> matches)
    {
        return TestServer.Quests.ById.Values
            .Where(quest => quest.QuestType == QuestTable.MainQuestType && quest.Missions.Count == 1)
            .OrderBy(quest => quest.QuestId)
            .FirstOrDefault(quest => matches(quest.Missions[0]));
    }

    private async Task<(TestClient Client, QuestDef Quest)> StartAsync(QuestDef quest, int level = 1)
    {
        var characterId = await _server.CreateCharacterAsync(level: level);
        await _server.AddQuestAsync(characterId, quest.QuestId);

        return (_server.Connect(characterId), quest);
    }

    private async Task<CharacterQuest> QuestAsync(TestClient client, QuestDef quest)
    {
        var row = await _server.QuestAsync(client.CharacterId, quest.QuestId);

        return row!;
    }

    [GameDataFact]
    public async Task A_level_row_completes_once_the_character_reaches_the_level()
    {
        if (OneRowQuest(row => row.IsLevel && row.MissionTarget > 1) is not { } levelQuest) return;

        var (client, quest) = await StartAsync(levelQuest, level: levelQuest.MissionTarget);

        await client.RunAsync<QuestService>((quests, ctx) => quests.CheckLevelMissionsAsync(ctx, client.CharacterId));

        Assert.Equal(QuestState.Completable, (await QuestAsync(client, quest)).State);
    }

    [GameDataFact]
    public async Task A_level_row_stays_open_one_level_short()
    {
        if (OneRowQuest(row => row.IsLevel && row.MissionTarget > 1) is not { } levelQuest) return;

        var (client, quest) = await StartAsync(levelQuest, level: levelQuest.MissionTarget - 1);

        await client.RunAsync<QuestService>((quests, ctx) => quests.CheckLevelMissionsAsync(ctx, client.CharacterId));

        Assert.Equal(QuestState.InProgress, (await QuestAsync(client, quest)).State);
        Assert.Empty(client.Sent);
    }

    [GameDataFact]
    public async Task A_gather_row_counts_its_own_object_only()
    {
        var gatherQuest = OneRowQuest(row => row.Type == QuestMissionType.ObjectQuestItemGet && row.MissionTarget > 0);
        if (gatherQuest is null) return;

        var (client, quest) = await StartAsync(gatherQuest);
        var objectId = quest.MissionTarget;

        await client.RunAsync<QuestService>((quests, ctx) =>
            quests.OnObjectGatheredAsync(ctx, client.CharacterId, objectId + 1, 0));
        var afterOtherObject = (await QuestAsync(client, quest)).CurrentCount;
        await client.RunAsync<QuestService>((quests, ctx) =>
            quests.OnObjectGatheredAsync(ctx, client.CharacterId, objectId, 0));

        Assert.Equal(0, afterOtherObject);
        Assert.Equal(1, (await QuestAsync(client, quest)).CurrentCount);
    }

    [GameDataFact]
    public async Task A_script_row_completes_on_the_quest_action_of_its_type()
    {
        if (OneRowQuest(row => row.Type == QuestMissionType.ScriptPlay) is not { } scriptQuest) return;

        var (client, quest) = await StartAsync(scriptQuest);

        await client.RunAsync<QuestService>((quests, ctx) =>
            quests.ActionAsync(ctx, client.CharacterId, quest.QuestId, (int)QuestMissionType.ScriptPlay));

        Assert.Equal(QuestState.Completable, (await QuestAsync(client, quest)).State);
    }

    [GameDataFact]
    public async Task A_script_row_ignores_a_quest_action_of_another_type()
    {
        if (OneRowQuest(row => row.Type == QuestMissionType.ScriptPlay) is not { } scriptQuest) return;

        var (client, quest) = await StartAsync(scriptQuest);

        await client.RunAsync<QuestService>((quests, ctx) =>
            quests.ActionAsync(ctx, client.CharacterId, quest.QuestId, (int)QuestMissionType.TrackerClick));

        Assert.Equal(QuestState.InProgress, (await QuestAsync(client, quest)).State);
    }

    [GameDataFact]
    public async Task A_tracker_report_completes_the_whole_row_at_once()
    {
        if (OneRowQuest(row => row.CompletesOnTracker && row.Count > 1) is not { } trackerQuest) return;

        var (client, quest) = await StartAsync(trackerQuest);
        var mission = quest.Missions[0];

        await client.RunAsync<QuestService>((quests, ctx) =>
            quests.TrackerAsync(ctx, client.CharacterId, quest.QuestId, mission.MissionType, mission.MissionTarget));

        var row = await QuestAsync(client, quest);
        Assert.Equal((QuestState.Completable, mission.Count), (row.State, row.CurrentCount));
    }

    [GameDataFact]
    public async Task A_tracker_report_for_another_target_is_ignored()
    {
        if (OneRowQuest(row => row.CompletesOnTracker && row.MissionTarget > 0) is not { } trackerQuest) return;

        var (client, quest) = await StartAsync(trackerQuest);
        var mission = quest.Missions[0];

        await client.RunAsync<QuestService>((quests, ctx) =>
            quests.TrackerAsync(ctx, client.CharacterId, quest.QuestId, mission.MissionType, mission.MissionTarget + 1));

        Assert.Equal((QuestState.InProgress, 0), await StateAsync(client, quest));
    }

    [GameDataFact]
    public async Task Finishing_a_quest_counts_for_the_rows_waiting_on_it()
    {
        var waiting = OneRowQuest(row =>
            row.Type == QuestMissionType.CompleteQuestCount && TestServer.Quests.Get(row.MissionTarget) is not null);
        if (waiting is null) return;

        var (client, quest) = await StartAsync(waiting);
        var awaited = quest.MissionTarget;
        await _server.AddQuestAsync(client.CharacterId, awaited);

        await client.RunAsync<QuestService>((quests, ctx) =>
            quests.CompleteAsync(ctx, client.CharacterId, awaited, pushEnd: false));

        Assert.Equal(QuestState.Completable, (await QuestAsync(client, quest)).State);
    }

    [GameDataFact]
    public async Task Progress_of_zero_still_counts_one()
    {
        if (TestServer.Quests.Get(StoryQuests.KillThree) is not { } killQuest) return;

        var (client, quest) = await StartAsync(killQuest);

        await client.RunAsync<QuestService>((quests, ctx) =>
            quests.ProgressAsync(ctx, client.CharacterId, quest.QuestId, amount: 0));

        Assert.Equal(1, (await QuestAsync(client, quest)).CurrentCount);
        var counter = Assert.Single(client.Received<_packet_s_change_quest_counter>(PacketType.GameClientChangeQuestCounter));
        Assert.Equal(1, counter.Count);
    }

    private async Task<(QuestState State, int Count)> StateAsync(TestClient client, QuestDef quest)
    {
        var row = await QuestAsync(client, quest);

        return (row.State, row.CurrentCount);
    }
}
