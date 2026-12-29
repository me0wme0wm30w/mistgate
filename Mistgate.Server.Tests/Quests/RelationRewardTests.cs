using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Progress;
using Mistgate.Domain.Quests;
using Mistgate.Game.Quests;
using Mistgate.GameData;
using Mistgate.GameData.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Login;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// Mystery (relation) quests and their episode rewards, through the quest packets: a relation quest is taken under its
/// RelationId once its open condition holds, its steps are turned in one by one and the last one ends it
/// (GAME_CLIENT_ENDQUEST_RELATION); an episode's reward is paid once, only after every relation quest of the episode is
/// finished, and the claim counts once on the Mystery episode play-data counter.
/// </summary>
public sealed class RelationRewardTests : IAsyncLifetime
{
    /// <summary>
    /// Episode 3 (type 1003): relation quests 51100..51600; 51100 and 51600 open once requests 4040100 and 4021600 are
    /// finished, 51200..51500 each once the previous one is.
    /// </summary>
    private const int EpisodeReward = 3;
    private const int EpisodeCounter = 100052;
    private static readonly int[] OpeningRequests = [4040100, 4021600];

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 60));
        foreach (var request in OpeningRequests)
        {
            await _server.AddQuestAsync(_client.CharacterId, request, QuestState.Completed);
        }
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static CsvRow Episode => TestServer.Data.Table("QUEST_RELATION_REWARD").Find("RelationRewardId", EpisodeReward)!;

    private static int[] RelationIds => RelationIdsOf(Episode);

    private static int[] RelationIdsOf(CsvRow episode) =>
        episode["RelationIDGroup"].Trim('(', ')').Split(',').Select(int.Parse).ToArray();

    private Task<long> CountAsync(int playDataId)
    {
        return _server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == _client.CharacterId && playData.PlayDataId == playDataId)
            .Select(playData => playData.Count)
            .SingleOrDefaultAsync());
    }

    private async Task<GAME_CLIENT_ENDQUEST_RELATION_PLUSREWARD> ClaimAsync()
    {
        _client.ClearSent();
        await _client.SendAsync<EndquestRelationPlusrewardHandler>(
            new CLIENT_GAME_ENDQUEST_RELATION_PLUSREWARD { RewardIndex = EpisodeReward });

        return _client.Received<GAME_CLIENT_ENDQUEST_RELATION_PLUSREWARD>(PacketType.GameClientEndquestRelationPlusreward).Single();
    }

    private async Task<bool> AcceptAsync(int relationId)
    {
        _client.ClearSent();
        await _client.SendAsync<AcceptSubquestHandler>(new CLIENT_GAME_ACCEPT_SUBQUEST
        {
            QuestIndex = relationId,
            QuestType = QuestTable.RelationQuestType,
        });

        return _client.Received<GAME_CLIENT_ADD_RELATION_QUEST>(PacketType.GameClientAddRelationQuest)
            .Any(added => added.QuestIndex == relationId);
    }

    /// <summary>Each step's objective done, then turned in after its end script, until the quest ends.</summary>
    private async Task FinishAsync(int relationId)
    {
        var steps = TestServer.Quests.Get(relationId)!.Missions.Count;
        _client.ClearSent();

        for (var step = 0; step < steps; step++)
        {
            await _client.RunAsync<QuestService>((quests, ctx) => quests.MarkCompletableAsync(ctx, _client.CharacterId, relationId));
            await _client.SendAsync<CompleteQuestHandler>(new _packet_c_completeQuest
            {
                QuestIndex = relationId,
                QuestType = QuestTable.RelationQuestType,
            });
        }

        var end = Assert.Single(_client.Received<GAME_CLIENT_ENDQUEST_RELATION>(PacketType.GameClientEndquestRelation));
        Assert.Equal(relationId, end.Index);
        Assert.Equal(0, end.Result);
        Assert.Equal(QuestState.Completed, (await _server.QuestAsync(_client.CharacterId, relationId))!.State);
    }

    [GameDataFact]
    public void Every_relation_quest_is_a_quest_with_its_steps()
    {
        var relations = TestServer.Data.Table("QUEST_RELATION").Rows.GroupBy(row => row.Int("RelationId")).ToList();

        Assert.All(relations, relation =>
        {
            var quest = TestServer.Quests.Get(relation.Key);
            Assert.NotNull(quest);
            Assert.Equal(QuestTable.RelationQuestType, quest.QuestType);
            Assert.Equal(relation.Count(), quest.Missions.Count);
        });
    }

    [GameDataFact]
    public async Task A_relation_quest_waits_for_the_one_that_opens_it()
    {
        Assert.False(await AcceptAsync(RelationIds[1]));

        Assert.True(await AcceptAsync(RelationIds[0]));
        await FinishAsync(RelationIds[0]);

        Assert.True(await AcceptAsync(RelationIds[1]));
    }

    [GameDataFact]
    public async Task A_relation_quest_reports_its_current_step_after_a_relog()
    {
        const int stepsDone = 3;
        var relationId = RelationIds[0];
        Assert.True(TestServer.Quests.Get(relationId)!.Missions.Count > stepsDone + 1);
        Assert.True(await AcceptAsync(relationId));

        for (var step = 0; step < stepsDone; step++)
        {
            await _client.RunAsync<QuestService>((quests, ctx) => quests.MarkCompletableAsync(ctx, _client.CharacterId, relationId));
            await _client.SendAsync<CompleteQuestHandler>(new _packet_c_completeQuest { QuestIndex = relationId });
        }

        _client.ClearSent();
        await _client.SendAsync<QuestRelationDataHandler>(new CLIENT_GAME_QUEST_RELATION_DATA());
        await _client.SendAsync<StartQuestHandler>(new _packet_c_startQuest { QuestIndex = relationId });

        var listed = _client.Received<GAME_CLIENT_QUEST_RELATION_DATA>(PacketType.GameClientQuestRelationData).Single()
            .RelationQuestInfos.Single(info => info.Index == relationId);
        var echoed = _client.Received<_packet_s_update_quest>(PacketType.GameClientUpdateQuest).Single();
        Assert.Equal(stepsDone + 1, listed.State);
        Assert.Equal(0, listed.Count);
        Assert.Equal(stepsDone + 1, echoed.State);
    }

    [GameDataFact]
    public async Task An_unfinished_episode_pays_nothing()
    {
        Assert.True(await AcceptAsync(RelationIds[0]));
        await FinishAsync(RelationIds[0]);

        var reply = await ClaimAsync();

        Assert.Equal((int)PacketError.QuestdailyNotClear, reply.Result);
        Assert.Equal(0, await CountAsync(EpisodeCounter));
    }

    [GameDataFact]
    public async Task A_finished_episode_pays_and_counts_once()
    {
        foreach (var relationId in RelationIds)
        {
            Assert.True(await AcceptAsync(relationId));
            await FinishAsync(relationId);
        }

        Assert.Equal(0, (await ClaimAsync()).Result);
        Assert.Equal((int)PacketError.EventPassAlreadyReward, (await ClaimAsync()).Result);
        Assert.Equal(1, await CountAsync(EpisodeCounter));
        Assert.Equal(RelationIds.Length, await CountAsync(4405));

        _client.ClearSent();
        await _client.SendAsync<QuestRelationDataHandler>(new CLIENT_GAME_QUEST_RELATION_DATA());
        var data = _client.Received<GAME_CLIENT_QUEST_RELATION_DATA>(PacketType.GameClientQuestRelationData).Single();
        Assert.Contains(data.RelationRewardQuestInfos, info => info.EpisodeIndex == EpisodeReward);
        Assert.Equal(RelationIds.Order(), data.EndReleationIndexs.Order());
    }
}
