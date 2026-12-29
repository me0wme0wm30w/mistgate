using Mistgate.Domain.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>TalkNPCFind rows: the client reports the finished talk as QUEST_ACTION {type 11, flag = NPC id}.</summary>
public sealed class TalkNpcQuestTests : IAsyncLifetime
{
    private const int TalkNpcFind = 11;

    private TestServer _server = null!;

    private long _characterId;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync();
        _client = _server.Connect(_characterId);

        await _server.AddQuestAsync(_characterId, StoryQuests.TalkToNpc);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task ActionAsync(int action, int flag)
    {
        var request = new _packet_c_quest_action { QuestIndex = StoryQuests.TalkToNpc, Action = action, Flag = flag };

        return _client.SendAsync<QuestActionHandler>(request);
    }

    private async Task<QuestState> TalkQuestStateAsync()
    {
        var quest = await _server.QuestAsync(_characterId, StoryQuests.TalkToNpc);

        return quest!.State;
    }

    // The row's NPC, or no NPC given.
    [GameDataTheory]
    [InlineData(StoryQuests.TalkNpcId)]
    [InlineData(0)]
    public async Task Talking_to_the_rows_npc_completes_the_row(int flag)
    {
        await ActionAsync(TalkNpcFind, flag);

        Assert.Equal(QuestState.Completable, await TalkQuestStateAsync());
        Assert.Single(_client.Received<_packet_s_completeQuest>(PacketType.GameClientCompleteQuest));
    }

    [GameDataFact]
    public async Task Talking_to_another_npc_does_not_count()
    {
        await ActionAsync(TalkNpcFind, StoryQuests.TalkNpcId + 1);

        var quest = await _server.QuestAsync(_characterId, StoryQuests.TalkToNpc);
        Assert.Equal((QuestState.InProgress, 0), (quest!.State, quest.CurrentCount));
    }

    [GameDataFact]
    public async Task Another_action_type_with_the_right_npc_does_not_count()
    {
        await ActionAsync(100, StoryQuests.TalkNpcId);

        Assert.Equal(QuestState.InProgress, await TalkQuestStateAsync());
    }

    [GameDataFact]
    public async Task Every_quest_action_is_acknowledged()
    {
        await ActionAsync(100, 0);

        var results = _client.Received<GAME_CLIENT_QUEST_ACTION_RESULT>(PacketType.GameClientQuestActionResult);
        var ack = Assert.Single(results);
        Assert.Equal((StoryQuests.TalkToNpc, 0), (ack.QuestIndex, ack.Result));
    }
}
