using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Domain.Progress;
using Mistgate.Domain.Trade;
using Mistgate.Game.Achievements;
using Mistgate.Game.Costs;
using Mistgate.Game.Items;
using Mistgate.Game.Quests;
using Mistgate.Game.Rewards;
using Mistgate.Game.Trade;
using Mistgate.GameData.Quests;
using Mistgate.Persistence;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Achievements;

/// <summary>
/// The play-data counters through the game flows that feed them: items obtained by type, grade and id, currency gained
/// and spent, items taken back out of storage (not obtained), finished quests by quest type with their rewards, and
/// missions by their mission group (first-time missions only).
/// </summary>
public sealed class PlayDataHookTests : IAsyncLifetime
{
    private const int MissionType = 2;

    /// <summary>A first-time mission of the Ginkgo Valley mission group (10101) and a repeatable one of the same group.</summary>
    private const int GinkgoValleyMission = 1007002;
    private const int GinkgoValleyRepeatMission = 2007010;
    private const int GinkgoValleyMissions = 550012;

    private TestServer _server = null!;
    private TestClient _client = null!;

    private long CharacterId => _client.CharacterId;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 30));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task<long> CountAsync(int playDataId)
    {
        return _server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == CharacterId && playData.PlayDataId == playDataId)
            .Select(playData => playData.Count)
            .SingleOrDefaultAsync());
    }

    [GameDataFact]
    public async Task An_item_obtained_counts_by_grade_and_by_its_own_id()
    {
        const int uncommonGrade = 2;
        const int magicOrb = 230120001;
        var uncommon = TestServer.Data.Table("ITEM").Rows.First(row => row.Int("Grade") == uncommonGrade).Int("ItemId");

        await _client.RunAsync<InventoryService>(async (inventory, _) =>
        {
            await inventory.AddItemAsync(CharacterId, uncommon, 3);
            await inventory.AddItemAsync(CharacterId, magicOrb);
            await inventory.SaveAsync();
        });

        Assert.True(await CountAsync(14241) >= 3);
        Assert.Equal(1, await CountAsync(10001));
    }

    [GameDataFact]
    public async Task Repeated_grants_merging_into_one_stack_count_every_item()
    {
        var stackable = TestServer.Data.Table("ITEM").Rows
            .First(row => row.Int("Stackable") > 0 && row.Int("Grade") == 3)
            .Int("ItemId");

        await _client.RunAsync<RewardService>(async (rewards, _) =>
        {
            var bag = new RewardBag();
            await rewards.GrantAsync(CharacterId, stackable, 2, bag, RewardService.TypeItem);
            await rewards.GrantAsync(CharacterId, stackable, 3, bag, RewardService.TypeItem);
            await rewards.SaveAsync();
        });

        await _client.RunAsync<ItemOpsService>(async (itemOps, _) =>
        {
            var changes = new ItemChanges();
            await itemOps.GiveItemAsync(CharacterId, stackable, 4, changes);
            await itemOps.GiveItemAsync(CharacterId, stackable, 1, changes);
            await itemOps.SaveAsync();
        });

        Assert.Equal(10, await CountAsync(14242));
    }

    [GameDataFact]
    public async Task Counting_stays_out_of_the_unit_of_work_that_feeds_it()
    {
        const int magicOrb = 230120001;
        var tracked = -1;

        await _client.RunAsync<InventoryService>(async (inventory, ctx) =>
        {
            await inventory.AddItemAsync(CharacterId, magicOrb);
            await inventory.SaveAsync();
            tracked = ctx.Services.GetRequiredService<GameDbContext>().ChangeTracker.Entries<CharacterPlayData>().Count();
        });

        Assert.Equal(0, tracked);
        Assert.Equal(1, await CountAsync(10001));
    }

    [GameDataFact]
    public async Task Counters_of_a_unit_of_work_are_counted_and_pushed_only_once_it_is_saved()
    {
        await _client.RunAsync<PlayDataService>(async (playData, ctx) =>
        {
            await playData.TrackAsync(ctx, CharacterId, PlayDataEvents.SkillEnhanced());

            Assert.Empty(_client.Received<GAME_CLIENT_SYNC_PLAY_DATA>(PacketType.GameClientSyncPlayData));
            Assert.Equal(0, await CountAsync(2501));

            await ctx.Services.GetRequiredService<GameDbContext>().SaveChangesAsync();
        });

        var sync = Assert.Single(_client.Received<GAME_CLIENT_SYNC_PLAY_DATA>(PacketType.GameClientSyncPlayData));
        Assert.Contains(sync.PlayDataList, entry => entry.PlayDataId == 2501 && entry.Count == 1);
        Assert.Equal(1, await CountAsync(2501));
    }

    [GameDataFact]
    public async Task Counters_of_a_unit_of_work_that_is_never_saved_do_not_count()
    {
        await _client.RunAsync<PlayDataService>((playData, ctx) =>
            playData.TrackAsync(ctx, CharacterId, PlayDataEvents.SkillEnhanced()));

        Assert.Empty(_client.Received<GAME_CLIENT_SYNC_PLAY_DATA>(PacketType.GameClientSyncPlayData));
        Assert.Equal(0, await CountAsync(2501));
    }

    [GameDataFact]
    public async Task Items_taken_out_of_storage_are_not_obtained_again()
    {
        const int magicOrb = 230120001;

        await _client.RunAsync<InventoryService>(async (inventory, _) =>
        {
            await inventory.AddItemAsync(CharacterId, magicOrb, obtained: false);
            await inventory.SaveAsync();
        });

        Assert.Equal(0, await CountAsync(10001));
    }

    [GameDataFact]
    public async Task Currency_gained_and_spent_count_by_currency()
    {
        await _client.RunAsync<InventoryService>(async (inventory, _) =>
        {
            await inventory.AddCurrencyAsync(CharacterId, MoneyId.Copper, 1000);
            await inventory.AddCurrencyAsync(CharacterId, MoneyId.Copper, -400);
            await inventory.AddCurrencyAsync(CharacterId, MoneyId.Darksteel, 50);
            await inventory.SaveAsync();
        });

        Assert.Equal(1000, await CountAsync(801));
        Assert.Equal(400, await CountAsync(1101));
        Assert.Equal(50, await CountAsync(806));
        Assert.Equal(0, await CountAsync(1106));
    }

    [GameDataFact]
    public async Task A_finished_main_quest_counts_by_quest_type_with_its_gold_reward()
    {
        var quest = TestServer.Quests.ById.Values
            .Where(candidate => candidate.QuestType == QuestTable.MainQuestType && candidate.RewardGold > 0)
            .OrderBy(candidate => candidate.QuestId)
            .First();
        await _server.AddQuestAsync(CharacterId, quest.QuestId);

        await _client.RunAsync<QuestService>((quests, ctx) =>
            quests.CompleteAsync(ctx, CharacterId, quest.QuestId, pushEnd: false));

        Assert.Equal(1, await CountAsync(4401));
        Assert.True(await CountAsync(801) >= quest.RewardGold);
    }

    [GameDataFact]
    public async Task Missions_count_on_their_mission_group_only_the_first_time_kind()
    {
        await CompleteMissionAsync(GinkgoValleyMission);
        await CompleteMissionAsync(GinkgoValleyRepeatMission);

        Assert.Equal(2, await CountAsync(4402));
        Assert.Equal(1, await CountAsync(GinkgoValleyMissions));
    }

    [GameDataFact]
    public async Task Completed_daily_tasks_count_for_the_daily_task_fame_quest()
    {
        await _client.RunAsync<PlayDataService>((playData, ctx) =>
            playData.RecordAsync(ctx, CharacterId, PlayDataEvents.DailyTaskCompleted(), 2));

        Assert.Equal(2, await CountAsync(30007));
        Assert.Equal(2, await CountAsync(4404));
    }

    [GameDataFact]
    public async Task Taking_back_a_trade_listing_is_not_an_item_obtained()
    {
        const int magicOrb = 230120001;
        var listing = new TradeListing
        {
            SellerId = CharacterId,
            ItemIndex = magicOrb,
            CostType = MoneyId.Gold,
            Price = 10,
            State = TradeListingState.OnSale,
        };
        await _server.WithDbAsync(async db =>
        {
            db.Set<TradeListing>().Add(listing);
            await db.SaveChangesAsync();
        });

        await _client.RunAsync<TradeService>((trades, _) => trades.CancelAsync(CharacterId, [(ulong)listing.Id]));

        Assert.Equal(1, await _server.WithDbAsync(db => db.Items.CountAsync(item => item.CharacterId == CharacterId)));
        Assert.Equal(0, await CountAsync(10001));
    }

    private Task CompleteMissionAsync(int missionId)
    {
        var mission = TestServer.Quests.ById[missionId];

        return _client.RunAsync<PlayDataService>((playData, ctx) =>
            playData.QuestCompletedAsync(ctx, CharacterId, 1, MissionType, mission));
    }
}
