using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Domain.Items;
using Mistgate.Domain.Progress;
using Mistgate.Domain.Quests;
using Mistgate.Game;
using Mistgate.Game.Quests;
using Mistgate.Game.Time;
using Mistgate.GameData.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// The limits and counters of request quests: instant completion costs the row's Proxy Orders and is limited per day
/// (the count starts over after the daily reset), and a finished request counts on the request play-data counters
/// (by the stage it was accepted in, the fame "Request Complete" counter and the counters naming that request).
/// </summary>
public sealed class RequestQuestLimitTests : IAsyncLifetime
{
    /// <summary>Known from level 1, accepted in stage 101001010; instant completion costs 15 Proxy Orders.</summary>
    private const int KillRequest = 4540100;
    private const int KillTarget = 302101001;
    private const int ProxyOrder = 1301202706;
    private const int ProxyOrdersNeeded = 15;
    private const int AcceptStageCounter = 44503;
    private const int RequestFameCounter = 4403;

    /// <summary>Request 4220600 opens after mission 2500022; counter 44000 counts it by id.</summary>
    private const int NamedRequest = 4220600;
    private const int NamedRequestMission = 2500022;
    private const int NamedRequestCounter = 44000;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task GiveProxyOrdersAsync(int count)
    {
        return _server.WithDbAsync(db =>
        {
            db.Items.Add(new InventoryItem { CharacterId = _client.CharacterId, ItemIndex = ProxyOrder, StackCount = count });

            return db.SaveChangesAsync();
        });
    }

    private Task<int> ProxyOrdersLeftAsync()
    {
        return _server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == _client.CharacterId && item.ItemIndex == ProxyOrder)
            .SumAsync(item => item.StackCount));
    }

    private Task SetUsedTodayAsync(int used, long at)
    {
        return _server.WithDbAsync(db =>
        {
            db.Set<ContentProgress>().Add(new ContentProgress
            {
                CharacterId = _client.CharacterId,
                Kind = ContentKinds.QuestImmediate,
                Key = QuestTable.RequestQuestType,
                Value = used,
                Time = at,
            });

            return db.SaveChangesAsync();
        });
    }

    private Task<long> CountAsync(int playDataId)
    {
        return _server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == _client.CharacterId && playData.PlayDataId == playDataId)
            .Select(playData => playData.Count)
            .SingleOrDefaultAsync());
    }

    private async Task AcceptAsync(int requestId)
    {
        await _client.SendAsync<AcceptSubquestHandler>(new CLIENT_GAME_ACCEPT_SUBQUEST
        {
            QuestIndex = requestId,
            QuestType = QuestTable.RequestQuestType,
        });
        Assert.Equal(QuestState.InProgress, (await _server.QuestAsync(_client.CharacterId, requestId))!.State);
    }

    private async Task<GAME_CLIENT_IMMEDIATELY_COMPLETE_QUEST> CompleteAtOnceAsync(int requestId)
    {
        _client.ClearSent();
        await _client.SendAsync<ImmediatelyCompleteQuestHandler>(new CLIENT_GAME_IMMEDIATELY_COMPLETE_QUEST
        {
            QuestIndex = requestId,
        });

        return _client.Received<GAME_CLIENT_IMMEDIATELY_COMPLETE_QUEST>(PacketType.GameClientImmediatelyCompleteQuest)
            .Single();
    }

    [GameDataFact]
    public async Task Instant_completion_spends_the_proxy_orders_and_ends_the_request()
    {
        await GiveProxyOrdersAsync(ProxyOrdersNeeded + 5);
        await AcceptAsync(KillRequest);

        var reply = await CompleteAtOnceAsync(KillRequest);

        Assert.Equal(0, reply.Result);
        Assert.Equal(1, reply.ImmediatelyCompleteCount);
        Assert.Equal(5, await ProxyOrdersLeftAsync());
        var end = Assert.Single(_client.Received<GAME_CLIENT_ENDQUEST_REQUEST>(PacketType.GameClientEndquestRequest));
        Assert.Equal(0, end.Result);
        Assert.Equal(QuestState.Completed, (await _server.QuestAsync(_client.CharacterId, KillRequest))!.State);
    }

    [GameDataFact]
    public async Task Instant_completion_without_enough_proxy_orders_changes_nothing()
    {
        await GiveProxyOrdersAsync(ProxyOrdersNeeded - 1);
        await AcceptAsync(KillRequest);

        var reply = await CompleteAtOnceAsync(KillRequest);

        Assert.Equal((int)PacketError.ItemNotEnoughCount, reply.Result);
        Assert.Equal(ProxyOrdersNeeded - 1, await ProxyOrdersLeftAsync());
        Assert.Empty(_client.Received<GAME_CLIENT_ENDQUEST_REQUEST>(PacketType.GameClientEndquestRequest));
        Assert.Equal(QuestState.InProgress, (await _server.QuestAsync(_client.CharacterId, KillRequest))!.State);
    }

    [GameDataFact]
    public async Task Instant_completion_of_a_request_not_accepted_is_refused()
    {
        await GiveProxyOrdersAsync(ProxyOrdersNeeded);

        var reply = await CompleteAtOnceAsync(KillRequest);

        Assert.Equal((int)PacketError.WarpNotDoingQuest, reply.Result);
        Assert.Equal(ProxyOrdersNeeded, await ProxyOrdersLeftAsync());
    }

    [GameDataFact]
    public async Task The_daily_limit_of_instant_completions_holds_until_the_daily_reset()
    {
        var limit = TestServer.Data.Table("SYSTEM_DATA").Rows.First().Int("RequestImmediatelyCompleteCount");
        Assert.True(limit > 0);
        await GiveProxyOrdersAsync(ProxyOrdersNeeded);
        await AcceptAsync(KillRequest);
        await SetUsedTodayAsync(limit, UnixTime.Now);

        var refused = await CompleteAtOnceAsync(KillRequest);

        Assert.Equal((int)PacketError.QuestdailyAllClearRepeatCount, refused.Result);
        Assert.Equal(limit, refused.ImmediatelyCompleteCount);
        Assert.Equal(ProxyOrdersNeeded, await ProxyOrdersLeftAsync());
    }

    [GameDataFact]
    public async Task Uses_before_the_last_daily_reset_no_longer_count()
    {
        var limit = TestServer.Data.Table("SYSTEM_DATA").Rows.First().Int("RequestImmediatelyCompleteCount");
        var lastReset = _server.Get<ResetClockRegistry>().LastDaily(UnixTime.Now);
        await GiveProxyOrdersAsync(ProxyOrdersNeeded);
        await AcceptAsync(KillRequest);
        await SetUsedTodayAsync(limit, lastReset - 1);

        var reply = await CompleteAtOnceAsync(KillRequest);

        Assert.Equal(0, reply.Result);
        Assert.Equal(1, reply.ImmediatelyCompleteCount);
    }

    [GameDataFact]
    public async Task A_finished_request_counts_by_its_accept_stage_and_on_the_fame_counter()
    {
        await AcceptAsync(KillRequest);
        await _client.RunAsync<QuestService>((quests, ctx) => quests.OnMonsterKilledAsync(ctx, _client.CharacterId, KillTarget));

        await _client.SendAsync<CommitSubquestHandler>(new CLIENT_GAME_COMMIT_SUBQUEST
        {
            QuestIndex = KillRequest,
            QuestType = QuestTable.RequestQuestType,
        });

        var end = Assert.Single(_client.Received<GAME_CLIENT_ENDQUEST_REQUEST>(PacketType.GameClientEndquestRequest));
        Assert.Equal(0, end.Result);
        Assert.Equal(1, await CountAsync(AcceptStageCounter));
        Assert.Equal(1, await CountAsync(RequestFameCounter));
    }

    [GameDataFact]
    public async Task A_finished_request_counts_on_the_counter_naming_it()
    {
        await _server.AddQuestAsync(_client.CharacterId, NamedRequestMission, QuestState.Completed);
        await AcceptAsync(NamedRequest);
        await _client.RunAsync<QuestService>((quests, ctx) => quests.MarkCompletableAsync(ctx, _client.CharacterId, NamedRequest));

        await _client.SendAsync<CommitSubquestHandler>(new CLIENT_GAME_COMMIT_SUBQUEST { QuestIndex = NamedRequest });

        Assert.Equal(1, await CountAsync(NamedRequestCounter));
    }
}
