using Microsoft.Extensions.DependencyInjection;
using Mistgate.Domain.Quests;
using Mistgate.Game.Combat;
using Mistgate.Game.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// The PhaseQuestComplete row of 100002330 (phasing 10027): START_PHASING_QUEST -> QUEST_ACTION_RESULT 110 ->
/// client-side
/// fight -> END_PHASING_QUEST {Success}. Covers the two field reports: a restart mid-fight (one 110, only as the answer
/// to
/// the client's own start) and leaving through the exit door after the boss died (row stays done), plus the failed
/// fight
/// (quest restarted at row 0, like the client's PHASE_FAILED rebuild) and the 111 answer for a missing PHASING row.
/// </summary>
public sealed class PhasingQuestTests : IAsyncLifetime
{
    private const int PhaseStartResult = 110;
    private const int PhaseStartFailed = 111;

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

    private Task OnPhasingRowAsync(QuestState state = QuestState.InProgress, int count = 1)
    {
        return _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, state, count);
    }

    private static Task StartPhasingAsync(TestClient client)
    {
        var request = new CLIENT_GAME_START_PHASING_QUEST { QuestIndex = StoryQuests.MoveThenPhase };

        return client.SendAsync<StartPhasingQuestHandler>(request);
    }

    private static Task EndPhasingAsync(TestClient client, int success)
    {
        var request = new CLIENT_GAME_END_PHASING_QUEST
        {
            QuestIndex = StoryQuests.MoveThenPhase,
            Flag = StoryQuests.Phasing,
            Success = success,
        };

        return client.SendAsync<EndPhasingQuestHandler>(request);
    }

    private Task TurnInAsync()
    {
        var request = new _packet_c_completeQuest { QuestIndex = StoryQuests.MoveThenPhase };

        return _client.SendAsync<CompleteQuestHandler>(request);
    }

    private static IReadOnlyList<GAME_CLIENT_QUEST_ACTION_RESULT> PhaseStarts(TestClient client)
    {
        return client.Received<GAME_CLIENT_QUEST_ACTION_RESULT>(PacketType.GameClientQuestActionResult)
            .Where(result => result.Result == PhaseStartResult)
            .ToList();
    }

    private async Task<QuestState> QuestStateAsync(int questIndex)
    {
        var quest = await _server.QuestAsync(_characterId, questIndex);

        return quest!.State;
    }

    private async Task<(QuestState State, int Count)> StateAsync()
    {
        var quest = await _server.QuestAsync(_characterId, StoryQuests.MoveThenPhase);

        return (quest!.State, quest.CurrentCount);
    }

    [GameDataFact]
    public async Task Start_answers_exactly_one_phase_start_for_the_quest()
    {
        await OnPhasingRowAsync();

        await StartPhasingAsync(_client);

        var start = Assert.Single(PhaseStarts(_client));
        Assert.Equal(StoryQuests.MoveThenPhase, start.QuestIndex);
    }

    [GameDataFact]
    public async Task Entering_the_stage_never_pushes_an_unsolicited_phase_start()
    {
        await OnPhasingRowAsync();

        // The row's own stage.
        await _client.EnterWorldAsync(StoryQuests.Stage, StoryQuests.MoveToX, StoryQuests.MoveToY);

        await _client.RunAsync<QuestService>((quests, ctx) => quests.OnStageEnteredAsync(ctx, _characterId));

        Assert.Empty(PhaseStarts(_client));
    }

    [GameDataFact]
    public async Task Winning_the_fight_completes_the_row_and_the_turn_in_finishes_the_quest()
    {
        await OnPhasingRowAsync();
        await StartPhasingAsync(_client);

        await EndPhasingAsync(_client, success: 1);

        Assert.Equal(QuestState.Completable, await QuestStateAsync(StoryQuests.MoveThenPhase));
        Assert.Single(_client.Received<_packet_s_completeQuest>(PacketType.GameClientCompleteQuest));

        await TurnInAsync();

        Assert.Equal(QuestState.Completed, await QuestStateAsync(StoryQuests.MoveThenPhase));
        Assert.NotNull(await _server.QuestAsync(_characterId, StoryQuests.AfterMoveThenPhase));
    }

    /// <summary>
    /// A failed fight (exit door, Success 0): the client rebuilds the story quest at row 0 / counter 0 and teleports to
    /// the
    /// row's PhaseExitCoordinate; the server restarts the quest the same way, re-arms the row-0 MoveTo and sends
    /// nothing.
    /// </summary>
    [GameDataFact]
    public async Task Leaving_a_running_fight_restarts_the_quest_at_row_0_with_its_move_to_armed()
    {
        await OnPhasingRowAsync();
        await StartPhasingAsync(_client);
        _client.ClearSent();

        await EndPhasingAsync(_client, success: 0);

        var quest = await _server.QuestAsync(_characterId, StoryQuests.MoveThenPhase);
        Assert.Equal((QuestState.InProgress, 0), (quest!.State, quest.CurrentCount));

        // No UPDATE_QUEST / COMPLETE_QUEST: the client already rebuilt the quest.
        Assert.Empty(_client.Sent);

        await _client.RunAsync<QuestService>((quests, ctx) =>
            quests.CheckArrivalAsync(ctx, _characterId, StoryQuests.MoveToX + 50, StoryQuests.MoveToY));

        Assert.Equal((QuestState.Completable, 1), await StateAsync());
    }

    [GameDataFact]
    public async Task After_a_failed_fight_walking_in_and_turning_in_row_0_starts_the_phase_again()
    {
        await OnPhasingRowAsync();
        await StartPhasingAsync(_client);
        await EndPhasingAsync(_client, success: 0);
        await _client.RunAsync<QuestService>((quests, ctx) =>
            quests.CheckArrivalAsync(ctx, _characterId, StoryQuests.MoveToX, StoryQuests.MoveToY));

        await TurnInAsync();

        // Back on the phasing row.
        Assert.Equal((QuestState.InProgress, 1), await StateAsync());

        _client.ClearSent();
        await StartPhasingAsync(_client);

        Assert.Single(PhaseStarts(_client));

        await EndPhasingAsync(_client, success: 1);

        Assert.Equal(QuestState.Completable, (await StateAsync()).State);
    }

    [GameDataFact]
    public async Task A_quest_without_a_phasing_row_is_answered_111_and_restarted()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.KillThree, QuestState.InProgress, 2);
        var request = new CLIENT_GAME_START_PHASING_QUEST { QuestIndex = StoryQuests.KillThree };

        await _client.SendAsync<StartPhasingQuestHandler>(request);

        var results = _client.Received<GAME_CLIENT_QUEST_ACTION_RESULT>(PacketType.GameClientQuestActionResult);
        var reply = Assert.Single(results);
        Assert.Equal(PhaseStartFailed, reply.Result);
        var quest = await _server.QuestAsync(_characterId, StoryQuests.KillThree);
        Assert.Equal(0, quest!.CurrentCount);
    }

    [GameDataFact]
    public async Task Restart_never_undoes_a_completable_row()
    {
        await OnPhasingRowAsync(QuestState.Completable, 2);
        var restarted = false;

        await _client.RunAsync<QuestLogService>(async (questLog, _) =>
        {
            restarted = await questLog.RestartAsync(_characterId, StoryQuests.MoveThenPhase);
        });

        Assert.False(restarted);
        Assert.Equal((QuestState.Completable, 2), await StateAsync());
    }

    /// <summary>
    /// Bug B: the exit door after the boss died used to reset the finished row, so the turn-in was ignored.
    /// </summary>
    [GameDataFact]
    public async Task Leaving_through_the_exit_door_after_winning_keeps_the_row_done_and_the_turn_in_works()
    {
        await OnPhasingRowAsync();
        await StartPhasingAsync(_client);
        await EndPhasingAsync(_client, success: 1);

        await EndPhasingAsync(_client, success: 0);

        var quest = await _server.QuestAsync(_characterId, StoryQuests.MoveThenPhase);
        Assert.Equal((QuestState.Completable, 2), (quest!.State, quest.CurrentCount));

        await TurnInAsync();

        Assert.Equal(QuestState.Completed, await QuestStateAsync(StoryQuests.MoveThenPhase));
        Assert.Equal(QuestState.InProgress, await QuestStateAsync(StoryQuests.AfterMoveThenPhase));
    }

    [GameDataFact]
    public async Task Leaving_after_the_quest_was_turned_in_changes_nothing()
    {
        await OnPhasingRowAsync(QuestState.Completed, 2);

        await EndPhasingAsync(_client, success: 0);

        Assert.Equal(QuestState.Completed, await QuestStateAsync(StoryQuests.MoveThenPhase));
    }

    /// <summary>
    /// Bug A: server restart mid-fight. The fight is client-side, so the database only holds the row as started
    /// (progress
    /// is recorded on END_PHASING_QUEST). The reconnecting client reloads the stage and re-runs the row itself; the
    /// server
    /// must answer that start once, and must not push its own start during the load.
    /// </summary>
    [GameDataFact]
    public async Task After_a_restart_mid_fight_the_client_gets_exactly_one_phase_start_and_can_finish_the_row()
    {
        // What the database kept: row 2 running, nothing counted.
        await OnPhasingRowAsync();
        var reconnected = _server.Connect(_characterId);
        await reconnected.EnterWorldAsync(StoryQuests.Stage, StoryQuests.MoveToX, StoryQuests.MoveToY);

        // The quest list at login, then END_LOADING.
        await reconnected.RunAsync<QuestService>((quests, ctx) => quests.RepairAsync(ctx, _characterId));
        await reconnected.RunAsync<QuestService>((quests, ctx) => quests.OnStageEnteredAsync(ctx, _characterId));

        Assert.Empty(PhaseStarts(reconnected));

        // The client re-runs the row.
        await StartPhasingAsync(reconnected);

        Assert.Single(PhaseStarts(reconnected));

        await EndPhasingAsync(reconnected, success: 1);

        Assert.Equal(QuestState.Completable, await QuestStateAsync(StoryQuests.MoveThenPhase));
    }

    [GameDataFact]
    public async Task Every_start_is_a_fresh_fight_for_the_phasing_monsters()
    {
        const int targetType = 2;
        const int monster = StoryQuests.KillTarget;
        var phasing = _server.Services.GetRequiredService<PhasingRegistry>();
        var fullHp = phasing.MaxHp(monster);
        await OnPhasingRowAsync();
        await StartPhasingAsync(_client);
        Assert.Equal(fullHp - 10, phasing.Damage(_characterId, targetType, 1, monster, 10));

        // For example a retry after leaving, or the client reconnected without a server restart.
        await StartPhasingAsync(_client);

        Assert.Equal(fullHp - 10, phasing.Damage(_characterId, targetType, 1, monster, 10));
    }
}
