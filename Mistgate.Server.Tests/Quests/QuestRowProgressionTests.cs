using Mistgate.Domain.Quests;
using Mistgate.Game.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// The row state machine on 100002330 (row 1 MoveTo, row 2 phasing): progress -> row done (Completable +
/// COMPLETE_QUEST) -> client turn-in -> next row (UPDATE_QUEST) ... last row -> END_QUEST with rewards and the next
/// quest.
/// </summary>
public sealed class QuestRowProgressionTests : IAsyncLifetime
{
    private TestServer _server = null!;

    private long _characterId;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync();
        _client = _server.Connect(_characterId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task ProgressAsync(int amount = 1)
    {
        return _client.RunAsync<QuestService>((quests, ctx) =>
            quests.ProgressAsync(ctx, _characterId, StoryQuests.MoveThenPhase, amount: amount));
    }

    private Task TurnInAsync()
    {
        var request = new _packet_c_completeQuest { QuestIndex = StoryQuests.MoveThenPhase };

        return _client.SendAsync<CompleteQuestHandler>(request);
    }

    private Task ArriveAsync(float x, float y)
    {
        return _client.RunAsync<QuestService>((quests, ctx) => quests.CheckArrivalAsync(ctx, _characterId, x, y));
    }

    private Task KillAsync(int monsterId)
    {
        return _client.RunAsync<QuestService>((quests, ctx) =>
            quests.OnMonsterKilledAsync(ctx, _characterId, monsterId));
    }

    private IReadOnlyList<_packet_s_change_quest_counter> CounterChanges()
    {
        return _client.Received<_packet_s_change_quest_counter>(PacketType.GameClientChangeQuestCounter);
    }

    private async Task<CharacterQuest> QuestAsync(int questIndex)
    {
        var quest = await _server.QuestAsync(_characterId, questIndex);

        return quest!;
    }

    [GameDataFact]
    public async Task Reaching_the_row_count_marks_the_row_completable_and_tells_the_client()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase);

        await ProgressAsync();

        var quest = await QuestAsync(StoryQuests.MoveThenPhase);
        Assert.Equal(QuestState.Completable, quest.State);
        Assert.Equal(1, quest.CurrentCount);
        var counter = Assert.Single(CounterChanges());
        Assert.Equal(1, counter.Count);
        Assert.Single(_client.Received<_packet_s_completeQuest>(PacketType.GameClientCompleteQuest));
    }

    [GameDataFact]
    public async Task Progress_never_spills_into_the_next_row()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase);

        await ProgressAsync(amount: 5);

        var quest = await QuestAsync(StoryQuests.MoveThenPhase);

        // The end of row 1, not row 2.
        Assert.Equal(1, quest.CurrentCount);
        Assert.Equal(QuestState.Completable, quest.State);
    }

    [GameDataFact]
    public async Task Progress_is_ignored_while_the_row_waits_for_its_turn_in()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, QuestState.Completable, 1);

        await ProgressAsync();

        Assert.Equal(1, (await QuestAsync(StoryQuests.MoveThenPhase)).CurrentCount);
        Assert.Empty(_client.Sent);
    }

    [GameDataFact]
    public async Task Turning_in_a_finished_middle_row_starts_the_next_row_with_update_quest()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, QuestState.Completable, 1);

        await TurnInAsync();

        var quest = await QuestAsync(StoryQuests.MoveThenPhase);
        Assert.Equal(QuestState.InProgress, quest.State);

        // The start of row 2.
        Assert.Equal(1, quest.CurrentCount);

        // Wire state = row index 1 + 1.
        var update = Assert.Single(_client.Received<_packet_s_update_quest>(PacketType.GameClientUpdateQuest));
        Assert.Equal(2, update.State);
        Assert.Empty(_client.Received<_packet_s_endQuest>(PacketType.GameClientEndQuest));
    }

    [GameDataFact]
    public async Task A_duplicate_turn_in_right_after_the_next_row_started_never_skips_that_row()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, QuestState.Completable, 1);
        await TurnInAsync();
        _client.ClearSent();

        await TurnInAsync();

        var quest = await QuestAsync(StoryQuests.MoveThenPhase);
        Assert.Equal(QuestState.InProgress, quest.State);
        Assert.Equal(1, quest.CurrentCount);
        Assert.Empty(_client.Sent);
        Assert.Null(await _server.QuestAsync(_characterId, StoryQuests.AfterMoveThenPhase));
    }

    [GameDataFact]
    public async Task Turning_in_the_last_row_completes_the_quest_pays_its_rewards_and_starts_the_next_story_step()
    {
        var definition = TestServer.Quests.Get(StoryQuests.MoveThenPhase)!;
        await _server.AddQuestAsync(
            _characterId,
            StoryQuests.MoveThenPhase,
            QuestState.Completable,
            definition.RequiredCount);

        await TurnInAsync();

        Assert.Equal(QuestState.Completed, (await QuestAsync(StoryQuests.MoveThenPhase)).State);
        var next = await QuestAsync(StoryQuests.AfterMoveThenPhase);
        Assert.Equal(QuestState.InProgress, next.State);
        Assert.Equal(0, next.CurrentCount);

        var end = Assert.Single(_client.Received<_packet_s_endQuest>(PacketType.GameClientEndQuest));
        Assert.Equal(0, end.Result);
        Assert.Equal(StoryQuests.MoveThenPhase, end.Endquestindex);
        var info = Assert.Single(end.Questinfos);
        Assert.Equal(StoryQuests.AfterMoveThenPhase, info.QuestIndex);

        // The next quest is on its first row.
        Assert.Equal(1, info.State);
        Assert.True(definition.RewardExp > 0);
        Assert.Equal(definition.RewardExp, (await _server.CharacterAsync(_characterId)).Exp);
    }

    [GameDataFact]
    public async Task Turning_in_an_already_completed_quest_answers_a_failed_end_quest_without_paying_again()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, QuestState.Completed, 2);

        await TurnInAsync();

        var end = Assert.Single(_client.Received<_packet_s_endQuest>(PacketType.GameClientEndQuest));
        Assert.Equal((int)PacketError.QuestdailyNotClear, end.Result);

        // No second payout.
        Assert.Equal(0L, (await _server.CharacterAsync(_characterId)).Exp);
    }

    [GameDataFact]
    public async Task Arriving_at_the_move_to_target_completes_the_row_and_nowhere_else_does()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase);
        await _client.RunAsync<QuestService>((quests, _) => quests.RefreshArrivalsAsync(_characterId));

        await ArriveAsync(StoryQuests.MoveToX + 1000, StoryQuests.MoveToY);

        Assert.Equal(QuestState.InProgress, (await QuestAsync(StoryQuests.MoveThenPhase)).State);

        await ArriveAsync(StoryQuests.MoveToX + 50, StoryQuests.MoveToY);

        Assert.Equal(QuestState.Completable, (await QuestAsync(StoryQuests.MoveThenPhase)).State);
    }

    [GameDataFact]
    public async Task Kills_count_only_for_the_row_target_and_complete_the_row_at_its_count()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.KillThree);

        await KillAsync(StoryQuests.KillTarget + 1);

        Assert.Equal(0, (await QuestAsync(StoryQuests.KillThree)).CurrentCount);

        for (var i = 0; i < 3; i++)
        {
            await KillAsync(StoryQuests.KillTarget);
        }

        var quest = await QuestAsync(StoryQuests.KillThree);
        Assert.Equal(3, quest.CurrentCount);
        Assert.Equal(QuestState.Completable, quest.State);
        Assert.Equal(new[] { 1, 2, 3 }, CounterChanges().Select(change => change.Count));
    }
}
