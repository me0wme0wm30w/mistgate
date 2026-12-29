using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Domain.Items;
using Mistgate.Domain.Quests;
using Mistgate.Game;
using Mistgate.Game.Costs;
using Mistgate.Game.Time;
using Mistgate.GameData.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Login;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// Instant completion of missions (QUEST_MISSION): only rows with IsImmediatelyComplete, for their
/// ImmediatelyCompleteCount Proxy Orders, at most SYSTEM_DATA.MissionImmediatelyCompleteCount per day (the count starts
/// over at the daily reset); a refusal names its reason and changes nothing. Quests without an instant completion
/// cost cannot be completed this way.
/// </summary>
public sealed class MissionImmediateCompleteTests : IAsyncLifetime
{
    /// <summary>Instant completion costs one Proxy Order.</summary>
    private const int InstantMission = 1009001;

    /// <summary>A mission without instant completion.</summary>
    private const int PlainMission = 1007002;

    /// <summary>A main story quest.</summary>
    private const int MainQuest = 101003050;

    private const int ProxyOrder = 1301202706;

    /// <summary>What <see cref="InstantMission"/> pays.</summary>
    private const long RewardGold = 3800;

    private const int RewardItem = 904200001;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 10));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static int DailyLimit => TestServer.Data.Table("SYSTEM_DATA").Rows.First().Int("MissionImmediatelyCompleteCount");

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

    private Task SetUsedAsync(int used, long at)
    {
        return _server.WithDbAsync(db =>
        {
            db.Set<ContentProgress>().Add(new ContentProgress
            {
                CharacterId = _client.CharacterId,
                Kind = ContentKinds.QuestImmediate,
                Key = QuestTable.SubQuestType,
                Value = used,
                Time = at,
            });

            return db.SaveChangesAsync();
        });
    }

    private async Task<GAME_CLIENT_IMMEDIATELY_COMPLETE_QUEST> CompleteAtOnceAsync(int questIndex)
    {
        _client.ClearSent();
        await _client.SendAsync<ImmediatelyCompleteQuestHandler>(new CLIENT_GAME_IMMEDIATELY_COMPLETE_QUEST
        {
            QuestIndex = questIndex,
        });

        return _client.Received<GAME_CLIENT_IMMEDIATELY_COMPLETE_QUEST>(PacketType.GameClientImmediatelyCompleteQuest)
            .Single();
    }

    private Task<QuestState?> StateAsync(int questIndex)
    {
        return _server.WithDbAsync(async db => (await db.Quests.AsNoTracking()
            .SingleOrDefaultAsync(quest => quest.CharacterId == _client.CharacterId && quest.QuestIndex == questIndex))?.State);
    }

    [GameDataFact]
    public async Task Instant_completion_of_a_mission_spends_its_proxy_orders_and_counts_the_use()
    {
        await GiveProxyOrdersAsync(3);
        await _server.AddQuestAsync(_client.CharacterId, InstantMission);

        var reply = await CompleteAtOnceAsync(InstantMission);

        Assert.Equal(0, reply.Result);
        Assert.Equal(1, reply.ImmediatelyCompleteCount);
        Assert.Equal(2, await ProxyOrdersLeftAsync());
        Assert.Contains(reply.ImmediatelyCompleteUseItems, stack => stack.Itemcount == 2);
        Assert.Equal(QuestState.Completed, await StateAsync(InstantMission));
    }

    [GameDataFact]
    public async Task Instant_completion_of_a_mission_sends_its_gold_and_items()
    {
        await GiveProxyOrdersAsync(1);
        await _server.AddQuestAsync(_client.CharacterId, InstantMission);

        await CompleteAtOnceAsync(InstantMission);

        AssertRewardsSent();
    }

    [GameDataFact]
    public async Task Handing_in_a_done_mission_sends_its_gold_and_items()
    {
        await _server.AddQuestAsync(_client.CharacterId, InstantMission, QuestState.Completable);
        _client.ClearSent();

        await _client.SendAsync<CommitSubquestHandler>(new CLIENT_GAME_COMMIT_SUBQUEST { QuestIndex = InstantMission });

        Assert.Equal(0, _client.Received<GAME_CLIENT_COMMIT_SUBQUEST>(PacketType.GameClientCommitSubquest).Single().Result);
        AssertRewardsSent();
    }

    /// <summary>The mission pays 3800 gold and one reward item: the balance and the item reach the client.</summary>
    private void AssertRewardsSent()
    {
        var costs = _client.Received<_packet_s_cost_info>(PacketType.GameClientCostInfo).Single();
        Assert.Contains(costs.CostInfo, cost => cost.CostSubType == MoneyId.Copper && cost.CurrentValue >= RewardGold);
        var items = _client.Received<GAME_CLIENT_NOTIFY_STAGE_CLEAR_UPDATE_ITEM>(PacketType.GameClientNotifyStageClearUpdateItem)
            .Single();
        Assert.Contains(items.UpdateItems, item => item.ItemIndex == RewardItem);
    }

    [GameDataFact]
    public async Task Instant_completion_without_proxy_orders_is_refused()
    {
        await _server.AddQuestAsync(_client.CharacterId, InstantMission);

        var reply = await CompleteAtOnceAsync(InstantMission);

        Assert.Equal((int)PacketError.ItemNotEnoughCount, reply.Result);
        Assert.Equal(QuestState.InProgress, await StateAsync(InstantMission));
    }

    [GameDataFact]
    public async Task Instant_completion_past_the_daily_limit_is_refused_until_the_reset()
    {
        Assert.True(DailyLimit > 0);
        await GiveProxyOrdersAsync(1);
        await _server.AddQuestAsync(_client.CharacterId, InstantMission);
        await SetUsedAsync(DailyLimit, UnixTime.Now);

        var refused = await CompleteAtOnceAsync(InstantMission);

        Assert.Equal((int)PacketError.QuestdailyAllClearRepeatCount, refused.Result);
        Assert.Equal(DailyLimit, refused.ImmediatelyCompleteCount);
        Assert.Equal(1, await ProxyOrdersLeftAsync());
        Assert.Equal(QuestState.InProgress, await StateAsync(InstantMission));
    }

    [GameDataFact]
    public async Task Uses_before_the_daily_reset_no_longer_count_against_the_limit()
    {
        var lastReset = _server.Get<ResetClockRegistry>().LastDaily(UnixTime.Now);
        await GiveProxyOrdersAsync(1);
        await _server.AddQuestAsync(_client.CharacterId, InstantMission);
        await SetUsedAsync(DailyLimit, lastReset - 1);

        var reply = await CompleteAtOnceAsync(InstantMission);

        Assert.Equal(0, reply.Result);
        Assert.Equal(1, reply.ImmediatelyCompleteCount);
    }

    [GameDataFact]
    public async Task A_mission_without_instant_completion_is_refused()
    {
        await GiveProxyOrdersAsync(1);
        await _server.AddQuestAsync(_client.CharacterId, PlainMission);

        var reply = await CompleteAtOnceAsync(PlainMission);

        Assert.Equal((int)PacketError.CommonCanNotUseContents, reply.Result);
        Assert.Equal(QuestState.InProgress, await StateAsync(PlainMission));
    }

    [GameDataFact]
    public async Task A_main_story_quest_cannot_be_completed_at_once()
    {
        await _server.AddQuestAsync(_client.CharacterId, MainQuest);

        var reply = await CompleteAtOnceAsync(MainQuest);

        Assert.Equal((int)PacketError.CommonCanNotUseContents, reply.Result);
        Assert.Equal(QuestState.InProgress, await StateAsync(MainQuest));
    }

    [GameDataFact]
    public async Task A_mission_not_taken_cannot_be_completed_at_once()
    {
        await GiveProxyOrdersAsync(1);

        var reply = await CompleteAtOnceAsync(InstantMission);

        Assert.Equal((int)PacketError.WarpNotDoingQuest, reply.Result);
        Assert.Equal(1, await ProxyOrdersLeftAsync());
    }

    [GameDataFact]
    public async Task The_quest_list_carries_todays_mission_instant_completions()
    {
        await SetUsedAsync(3, UnixTime.Now);

        await _client.SendAsync<CharacterSubQuestHandler>(new CLIENT_GAME_CHARACTER_SUB_QUEST());

        var list = _client.Received<GAME_CLIENT_CHARACTER_SUB_QUEST>(PacketType.GameClientCharacterSubQuest).Single();
        Assert.Contains(list.ImmediatelyCompleteInfos, info => info.QuestType == QuestTable.SubQuestType && info.Count == 3);
    }
}
