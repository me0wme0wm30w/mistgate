using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.Game.Costs;
using Mistgate.Game.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// A mission (QUEST_MISSION) is handed in only once its objective is done, whatever turn-in packet the client sends
/// (quest end, quest complete); only the instant completion finishes an unfinished one.
/// </summary>
public sealed class MissionTurnInTests : IAsyncLifetime
{
    /// <summary>Kill 20 monsters of group 12; pays copper.</summary>
    private const int Mission = 1007002;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 10));
        await _server.AddQuestAsync(_client.CharacterId, Mission);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task<long> CopperAsync()
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == _client.CharacterId && currency.CostSubType == MoneyId.Copper)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    private async Task AssertUnfinishedAsync()
    {
        Assert.Equal(QuestState.InProgress, (await _server.QuestAsync(_client.CharacterId, Mission))!.State);
        Assert.Equal(0, await CopperAsync());
        Assert.DoesNotContain(_client.Received<_packet_s_endQuest>(PacketType.GameClientEndQuest), end => end.Result == 0);
    }

    [GameDataFact]
    public async Task Ending_an_unfinished_mission_is_refused()
    {
        await _client.SendAsync<EndQuestHandler>(new _packet_c_endQuest { QuestIndex = Mission });

        await AssertUnfinishedAsync();
    }

    [GameDataFact]
    public async Task Completing_an_unfinished_mission_is_refused()
    {
        await _client.SendAsync<CompleteQuestHandler>(new _packet_c_completeQuest { QuestIndex = Mission });

        await AssertUnfinishedAsync();
    }

    [GameDataFact]
    public async Task A_mission_whose_objective_is_done_is_handed_in()
    {
        await _client.RunAsync<QuestService>((quests, ctx) => quests.MarkCompletableAsync(ctx, _client.CharacterId, Mission));

        await _client.SendAsync<EndQuestHandler>(new _packet_c_endQuest { QuestIndex = Mission });

        Assert.Equal(QuestState.Completed, (await _server.QuestAsync(_client.CharacterId, Mission))!.State);
        Assert.True(await CopperAsync() > 0);
    }
}
