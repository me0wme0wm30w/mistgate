using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.Game.Costs;
using Mistgate.Game.Quests;
using Mistgate.GameData.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Login;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// Request quests through the quest packets: a request is known once its open condition holds, accepted from its
/// client (one at a time), progressed by its mission, handed in for its rewards (the character's class entry of
/// per-class items) and listed with the side quests; finishing one makes the requests it opens known, and the Mystery
/// quests that wait for it can be taken.
/// </summary>
public sealed class RequestQuestTests : IAsyncLifetime
{
    /// <summary>Known from level 1: kill one monster 302101001; accepted in stage 101001010.</summary>
    private const int KillRequest = 4540100;
    private const int KillTarget = 302101001;

    /// <summary>Known from level 120; finishing it opens <see cref="FollowUpRequest"/> (open value 4710101).</summary>
    private const int LevelRequest = 4710100;
    private const int FollowUpRequest = 4710600;
    private const int OtherLevelRequest = 4710200;

    /// <summary>Known after main quest 101003050; rewards one class-specific item.</summary>
    private const int ClassRewardRequest = 4000200;
    private const int OpeningMainQuest = 101003050;

    /// <summary>Mystery quest 50100 opens after request 4000400 (open value 4000401).</summary>
    private const int MysteryAfterRequest = 50100;
    private const int MysteryRequest = 4000400;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task<TestClient> PlayerAsync(int level = 1, int classId = 1)
    {
        return _server.Connect(await _server.CreateCharacterAsync(classId, level));
    }

    private static async Task<bool> AcceptAsync(TestClient client, int requestId)
    {
        client.ClearSent();
        await client.SendAsync<AcceptSubquestHandler>(new CLIENT_GAME_ACCEPT_SUBQUEST
        {
            QuestIndex = requestId,
            QuestType = QuestTable.RequestQuestType,
        });

        return client.Received<GAME_CLIENT_ADD_QUEST_REQUEST>(PacketType.GameClientAddQuestRequest)
            .Any(added => added.QuestIndex == requestId && added.State == (int)QuestState.InProgress);
    }

    private static async Task<GAME_CLIENT_ENDQUEST_REQUEST> HandInAsync(TestClient client, int requestId)
    {
        client.ClearSent();
        await client.SendAsync<CompleteQuestHandler>(new _packet_c_completeQuest
        {
            QuestIndex = requestId,
            QuestType = QuestTable.RequestQuestType,
        });

        return client.Received<GAME_CLIENT_ENDQUEST_REQUEST>(PacketType.GameClientEndquestRequest).Single();
    }

    private static async Task<GAME_CLIENT_CHARACTER_SUB_QUEST> QuestListAsync(TestClient client)
    {
        client.ClearSent();
        await client.SendAsync<CharacterSubQuestHandler>(new CLIENT_GAME_CHARACTER_SUB_QUEST());

        return client.Received<GAME_CLIENT_CHARACTER_SUB_QUEST>(PacketType.GameClientCharacterSubQuest).Single();
    }

    private static Task ObjectiveDoneAsync(TestClient client, int requestId)
    {
        return client.RunAsync<QuestService>((quests, ctx) => quests.MarkCompletableAsync(ctx, client.CharacterId, requestId));
    }

    [GameDataFact]
    public void Every_request_row_is_a_request_quest_with_one_mission()
    {
        var rows = TestServer.Data.Table("QUEST_REQUEST").Rows.ToList();

        Assert.NotEmpty(rows);
        Assert.All(rows, row =>
        {
            var quest = TestServer.Quests.Get(row.Int("RequestId"));
            Assert.NotNull(quest);
            Assert.Equal(QuestTable.RequestQuestType, quest.QuestType);
            Assert.Single(quest.Missions);
            Assert.Equal(row.Int("RequestStageId"), quest.MissionStageId);
        });
    }

    [GameDataFact]
    public async Task A_request_is_accepted_progressed_by_its_mission_and_handed_in_for_its_rewards()
    {
        var client = await PlayerAsync();
        Assert.True(await AcceptAsync(client, KillRequest));

        client.ClearSent();
        await client.RunAsync<QuestService>((quests, ctx) => quests.OnMonsterKilledAsync(ctx, client.CharacterId, KillTarget));
        var done = Assert.Single(client.Received<_packet_s_completeQuest>(PacketType.GameClientCompleteQuest));
        Assert.Equal(QuestTable.RequestQuestType, done.QuestType);

        var end = await HandInAsync(client, KillRequest);

        Assert.Equal(0, end.Result);
        Assert.Equal(KillRequest, end.Index);
        Assert.Equal((int)QuestState.Completed, end.State);
        Assert.Contains(end.CostInfos, cost => cost.CostSubType == MoneyId.Copper && cost.CurrentValue > 0);
        Assert.Equal(QuestState.Completed, (await _server.QuestAsync(client.CharacterId, KillRequest))!.State);
        Assert.True((await _server.CharacterAsync(client.CharacterId)).Level > 1);
    }

    [GameDataFact]
    public async Task A_request_cannot_be_handed_in_before_its_objective_is_done()
    {
        var client = await PlayerAsync();
        Assert.True(await AcceptAsync(client, KillRequest));

        var end = await HandInAsync(client, KillRequest);

        Assert.Equal((int)PacketError.QuestdailyNotClear, end.Result);
        Assert.Equal(QuestState.InProgress, (await _server.QuestAsync(client.CharacterId, KillRequest))!.State);
    }

    [GameDataTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(8)]
    public async Task Each_class_receives_its_own_reward_item(int classId)
    {
        var client = await PlayerAsync(level: 10, classId);
        await _server.AddQuestAsync(client.CharacterId, OpeningMainQuest, QuestState.Completed);
        Assert.True(await AcceptAsync(client, ClassRewardRequest));
        await ObjectiveDoneAsync(client, ClassRewardRequest);

        var end = await HandInAsync(client, ClassRewardRequest);

        var expected = TestServer.Quests.Get(ClassRewardRequest)!.RewardItems[0].ItemFor(classId);
        Assert.Equal(0, end.Result);
        Assert.Contains(end.RewardItem, item => item.ItemIndex == (uint)expected);
    }

    [GameDataFact]
    public async Task A_request_is_refused_until_its_open_condition_holds()
    {
        var low = await PlayerAsync(level: 119);
        Assert.False(await AcceptAsync(low, LevelRequest));

        var high = await PlayerAsync(level: 120);
        Assert.True(await AcceptAsync(high, LevelRequest));
        Assert.False(await AcceptAsync(high, FollowUpRequest));
    }

    [GameDataFact]
    public async Task Accepting_another_request_abandons_the_one_in_progress()
    {
        var client = await PlayerAsync(level: 120);
        Assert.True(await AcceptAsync(client, LevelRequest));

        Assert.True(await AcceptAsync(client, OtherLevelRequest));

        var abandoned = Assert.Single(client.Received<GAME_CLIENT_CANCEL_SUBQUEST>(PacketType.GameClientCancelSubquest));
        Assert.Equal(LevelRequest, abandoned.QuestIndex);
        Assert.Null(await _server.QuestAsync(client.CharacterId, LevelRequest));
        Assert.Equal(QuestState.InProgress, (await _server.QuestAsync(client.CharacterId, OtherLevelRequest))!.State);

        // An abandoned request stays known and can be accepted again.
        Assert.True(await AcceptAsync(client, LevelRequest));
    }

    [GameDataFact]
    public async Task Finishing_a_request_announces_the_requests_it_opens()
    {
        var client = await PlayerAsync(level: 120);
        Assert.True(await AcceptAsync(client, LevelRequest));
        await ObjectiveDoneAsync(client, LevelRequest);

        Assert.Equal(0, (await HandInAsync(client, LevelRequest)).Result);

        var found = client.Received<GAME_CLIENT_ADD_QUEST_REQUEST>(PacketType.GameClientAddQuestRequest);
        Assert.Contains(found, added => added.QuestIndex == FollowUpRequest && added.State == 0 && added.Seq == 1);
        Assert.True(await AcceptAsync(client, FollowUpRequest));
    }

    [GameDataFact]
    public async Task The_quest_list_carries_known_taken_and_finished_requests()
    {
        var client = await PlayerAsync(level: 120);
        await _server.AddQuestAsync(client.CharacterId, KillRequest, QuestState.Completed);
        Assert.True(await AcceptAsync(client, LevelRequest));

        var list = await QuestListAsync(client);

        Assert.Contains(KillRequest, list.EndReqquestIndexs);
        Assert.Contains(list.RequestQuestInfos, info => info.QuestIndex == LevelRequest && info.State == 1);
        Assert.Contains(list.RequestQuestInfos, info => info.QuestIndex == OtherLevelRequest && info.State == 0);
        Assert.DoesNotContain(list.RequestQuestInfos, info => info.QuestIndex == FollowUpRequest);
        Assert.Contains(list.ActiveQuestinfos, quest => quest.QuestIndex == LevelRequest
            && quest.QuestType == QuestTable.RequestQuestType);
        Assert.DoesNotContain(LevelRequest, list.SubquestIndexs);
        Assert.DoesNotContain(KillRequest, list.EndSubquestIndexs);
        Assert.Contains(list.ImmediatelyCompleteInfos, info => info.QuestType == QuestTable.RequestQuestType);
    }

    [GameDataFact]
    public async Task A_request_waiting_for_its_reward_is_not_handed_in_by_the_login_repair()
    {
        var client = await PlayerAsync();
        Assert.True(await AcceptAsync(client, KillRequest));
        await ObjectiveDoneAsync(client, KillRequest);

        await client.RunAsync<QuestService>((quests, ctx) => quests.RepairAsync(ctx, client.CharacterId));

        Assert.Equal(QuestState.Completable, (await _server.QuestAsync(client.CharacterId, KillRequest))!.State);
    }

    [GameDataFact]
    public async Task A_mystery_quest_waiting_for_a_request_opens_once_it_is_finished()
    {
        var client = await PlayerAsync(level: 60);

        await client.RunAsync<RelationQuestService>(async (relations, _) =>
            Assert.False(await relations.CanAcceptAsync(client.CharacterId, MysteryAfterRequest)));

        await _server.AddQuestAsync(client.CharacterId, MysteryRequest, QuestState.Completed);

        await client.RunAsync<RelationQuestService>(async (relations, _) =>
            Assert.True(await relations.CanAcceptAsync(client.CharacterId, MysteryAfterRequest)));
    }

    [GameDataFact]
    public async Task Ending_an_unfinished_request_through_the_quest_end_is_refused()
    {
        var client = await PlayerAsync();
        Assert.True(await AcceptAsync(client, KillRequest));
        var copperBefore = await CopperAsync(client);

        client.ClearSent();
        await client.SendAsync<EndQuestHandler>(new _packet_c_endQuest { QuestIndex = KillRequest });

        Assert.Equal(QuestState.InProgress, (await _server.QuestAsync(client.CharacterId, KillRequest))!.State);
        Assert.Equal(copperBefore, await CopperAsync(client));
        Assert.DoesNotContain(client.Received<GAME_CLIENT_ENDQUEST_REQUEST>(PacketType.GameClientEndquestRequest),
            end => end.Result == 0);
    }

    [GameDataFact]
    public async Task A_request_waiting_for_its_reward_is_kept_when_another_is_accepted()
    {
        var client = await PlayerAsync(level: 120);
        Assert.True(await AcceptAsync(client, LevelRequest));
        await ObjectiveDoneAsync(client, LevelRequest);

        Assert.True(await AcceptAsync(client, OtherLevelRequest));

        Assert.Empty(client.Received<GAME_CLIENT_CANCEL_SUBQUEST>(PacketType.GameClientCancelSubquest));
        Assert.Equal(QuestState.Completable, (await _server.QuestAsync(client.CharacterId, LevelRequest))!.State);
        Assert.Equal(0, (await HandInAsync(client, LevelRequest)).Result);
    }

    private Task<long> CopperAsync(TestClient client)
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == client.CharacterId && currency.CostSubType == MoneyId.Copper)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    [GameDataFact]
    public async Task Request_progress_is_stored_with_the_request_quest_type()
    {
        var client = await PlayerAsync();
        Assert.True(await AcceptAsync(client, KillRequest));

        var stored = await _server.WithDbAsync(db => db.Quests.AsNoTracking()
            .SingleAsync(quest => quest.CharacterId == client.CharacterId && quest.QuestIndex == KillRequest));

        Assert.Equal(QuestTable.RequestQuestType, stored.QuestType);
    }
}
