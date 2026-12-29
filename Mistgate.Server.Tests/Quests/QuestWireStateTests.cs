using Mistgate.Domain.Quests;
using Mistgate.Game.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// ToWire: main story quests carry State = row + 1 and the count inside that row; other states pass through.
/// </summary>
public sealed class QuestWireStateTests : IAsyncLifetime
{
    private TestServer _server = null!;

    private long _characterId;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task<_character_quest> WireAsync()
    {
        var quest = (await _server.QuestAsync(_characterId, StoryQuests.MoveThenPhase))!;
        _character_quest? wire = null;

        await _server.Connect(_characterId).RunAsync<QuestLogService>((quests, _) =>
        {
            wire = quests.ToWire(quest);

            return Task.CompletedTask;
        });

        return wire!;
    }

    // Row 1 running; row 1 done, waiting for the turn-in; row 2 (phasing) running; row 2 done.
    [GameDataTheory]
    [InlineData(QuestState.InProgress, 0, 1, 0)]
    [InlineData(QuestState.Completable, 1, 1, 1)]
    [InlineData(QuestState.InProgress, 1, 2, 0)]
    [InlineData(QuestState.Completable, 2, 2, 1)]
    public async Task Main_quest_wire_state_is_row_plus_one_with_count_inside_the_row(
        QuestState state,
        int count,
        int wireState,
        int wireCount)
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, state, count);

        var wire = await WireAsync();

        Assert.Equal(wireState, wire.State);
        Assert.Equal(wireCount, wire.CurrentCount);
    }

    [GameDataFact]
    public async Task Completed_quest_is_sent_as_completed()
    {
        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase, QuestState.Completed, 2);

        var wire = await WireAsync();

        Assert.Equal((int)QuestState.Completed, wire.State);
    }
}
