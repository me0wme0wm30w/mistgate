using Mistgate.Domain.Quests;
using Mistgate.Game.Quests;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// ResetAsync (failed row): only a running row goes back to its start; finished work is never undone.
/// </summary>
public sealed class QuestResetTests : IAsyncLifetime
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

    private Task ResetAsync(int questIndex)
    {
        return _client.RunAsync<QuestLogService>((questLog, _) => questLog.ResetAsync(_characterId, questIndex));
    }

    [GameDataFact]
    public async Task A_running_row_goes_back_to_its_own_start()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.KillThree, QuestState.InProgress, 2);

        await ResetAsync(StoryQuests.KillThree);

        var quest = await _server.QuestAsync(_characterId, StoryQuests.KillThree);
        Assert.Equal((QuestState.InProgress, 0), (quest!.State, quest.CurrentCount));
    }

    [GameDataFact]
    public async Task A_running_second_row_keeps_the_first_rows_progress()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, QuestState.InProgress, 1);

        await ResetAsync(StoryQuests.MoveThenPhase);

        var quest = await _server.QuestAsync(_characterId, StoryQuests.MoveThenPhase);
        Assert.Equal(1, quest!.CurrentCount);
    }

    [GameDataTheory]
    [InlineData(QuestState.Completable, 3)]
    [InlineData(QuestState.Completed, 3)]
    public async Task A_finished_row_or_quest_is_never_undone(QuestState state, int count)
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.KillThree, state, count);

        await ResetAsync(StoryQuests.KillThree);

        var quest = await _server.QuestAsync(_characterId, StoryQuests.KillThree);
        Assert.Equal((state, count), (quest!.State, quest.CurrentCount));
    }
}
