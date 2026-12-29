using Mistgate.Domain.Quests;
using Mistgate.Game.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// Login repair: a row left Completable (objective done, client closed before acknowledging) cannot be resumed by the
/// client, so the login moves it on silently - the quest list sent right after carries the new state.
/// </summary>
public sealed class QuestRepairTests : IAsyncLifetime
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

    [GameDataFact]
    public async Task A_completable_middle_row_moves_on_to_the_next_row_without_pushing_update_quest()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, QuestState.Completable, 1);

        await _client.RunAsync<QuestService>((quests, ctx) => quests.RepairAsync(ctx, _characterId));

        var quest = await _server.QuestAsync(_characterId, StoryQuests.MoveThenPhase);
        Assert.Equal(QuestState.InProgress, quest!.State);
        Assert.Equal(1, quest.CurrentCount);
        Assert.Empty(_client.Received<_packet_s_update_quest>(PacketType.GameClientUpdateQuest));
        Assert.Equal(2, await WireStateAsync(StoryQuests.MoveThenPhase));
    }

    [GameDataFact]
    public async Task A_completable_last_row_completes_the_quest_and_adds_the_next_step()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, QuestState.Completable, 2);

        await _client.RunAsync<QuestService>((quests, ctx) => quests.RepairAsync(ctx, _characterId));

        var finished = await _server.QuestAsync(_characterId, StoryQuests.MoveThenPhase);
        var next = await _server.QuestAsync(_characterId, StoryQuests.AfterMoveThenPhase);
        Assert.Equal(QuestState.Completed, finished!.State);
        Assert.Equal(QuestState.InProgress, next!.State);
    }

    [GameDataFact]
    public async Task In_progress_and_completed_quests_are_left_alone()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, QuestState.InProgress, 1);
        await _server.AddQuestAsync(_characterId, StoryQuests.TalkToNpc, QuestState.Completed, 1);

        await _client.RunAsync<QuestService>((quests, ctx) => quests.RepairAsync(ctx, _characterId));

        var running = await _server.QuestAsync(_characterId, StoryQuests.MoveThenPhase);
        Assert.Equal((QuestState.InProgress, 1), (running!.State, running.CurrentCount));
        var completed = await _server.QuestAsync(_characterId, StoryQuests.TalkToNpc);
        Assert.Equal(QuestState.Completed, completed!.State);
        Assert.Empty(_client.Sent);
    }

    private async Task<int> WireStateAsync(int questIndex)
    {
        var state = 0;

        await _client.RunAsync<QuestLogService>(async (questLog, _) =>
        {
            state = await questLog.WireStateAsync(_characterId, questIndex);
        });

        return state;
    }
}
