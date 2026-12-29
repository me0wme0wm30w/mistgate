using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.Game.Costs;
using Mistgate.Game.Quests;
using Mistgate.GameData.Quests;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// QuestService.CompleteAsync: gold, currency and item rewards of real story quests, the next story step, and quests
/// that cannot be completed. Tests are skipped when the tables hold no quest of the needed shape.
/// </summary>
public sealed class QuestRewardTests : IAsyncLifetime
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

    private static QuestDef? MainQuest(Func<QuestDef, bool> matches)
    {
        return TestServer.Quests.ById.Values
            .Where(quest => quest.QuestType == QuestTable.MainQuestType)
            .OrderBy(quest => quest.QuestId)
            .FirstOrDefault(matches);
    }

    private async Task<QuestEndResult?> CompleteAsync(int questIndex)
    {
        QuestEndResult? result = null;

        await _client.RunAsync<QuestService>(async (quests, ctx) =>
        {
            result = await quests.CompleteAsync(ctx, _characterId, questIndex, pushEnd: false);
        });

        return result;
    }

    private Task<long> CurrencyAsync(int costType)
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == _characterId && currency.CostSubType == costType)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    [GameDataFact]
    public async Task Gold_reward_is_paid_as_copper_and_reported_as_the_new_balance()
    {
        var quest = MainQuest(candidate => candidate.RewardGold > 0 && candidate.RewardCostId != MoneyId.Copper);
        if (quest is null) return;

        await _server.AddQuestAsync(_characterId, quest.QuestId);

        var result = await CompleteAsync(quest.QuestId);

        Assert.Equal(quest.RewardGold, await CurrencyAsync(MoneyId.Copper));
        var copper = Assert.Single(result!.Costs, cost => cost.CostSubType == MoneyId.Copper);
        Assert.Equal(quest.RewardGold, copper.CurrentValue);
    }

    [GameDataFact]
    public async Task Currency_reward_is_added_to_that_currency()
    {
        var quest = MainQuest(candidate => candidate.RewardCostId > 0
            && candidate.RewardCostId != MoneyId.Copper
            && candidate.RewardCostCount > 0);
        if (quest is null) return;

        await _server.AddQuestAsync(_characterId, quest.QuestId);

        await CompleteAsync(quest.QuestId);

        Assert.Equal(quest.RewardCostCount, await CurrencyAsync(quest.RewardCostId));
    }

    [GameDataFact]
    public async Task Item_rewards_go_into_the_inventory()
    {
        if (MainQuest(candidate => candidate.RewardItems.Length > 0) is not { } quest) return;

        await _server.AddQuestAsync(_characterId, quest.QuestId);

        var result = await CompleteAsync(quest.QuestId);

        var owned = await _server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == _characterId)
            .Select(item => item.ItemIndex)
            .ToListAsync());
        Assert.All(quest.RewardItems, reward => Assert.Contains(reward.ItemFor(1), owned));
        Assert.Equal(quest.RewardItems.Length, result!.RewardItems.Count);
    }

    [GameDataTheory]
    [InlineData(1, 302201002)]
    [InlineData(2, 302202002)]
    public async Task Per_class_item_rewards_give_each_class_its_own_item(int classId, int expectedItem)
    {
        // Its first reward column lists one item per class, in class id order.
        const int perClassRewardQuest = 101004950;
        var characterId = await _server.CreateCharacterAsync(classId: classId);
        await _server.AddQuestAsync(characterId, perClassRewardQuest);

        await _server.Connect(characterId).RunAsync<QuestService>((quests, ctx) =>
            quests.CompleteAsync(ctx, characterId, perClassRewardQuest, pushEnd: false));

        var owned = await _server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == characterId)
            .Select(item => item.ItemIndex)
            .ToListAsync());
        Assert.Contains(expectedItem, owned);
    }

    [GameDataFact]
    public async Task A_completed_quest_is_marked_fully_counted()
    {
        if (TestServer.Quests.Get(StoryQuests.MoveThenPhase) is not { } quest) return;

        await _server.AddQuestAsync(_characterId, quest.QuestId, QuestState.InProgress, 1);

        await CompleteAsync(quest.QuestId);

        var row = await _server.QuestAsync(_characterId, quest.QuestId);
        Assert.Equal((QuestState.Completed, quest.RequiredCount), (row!.State, row.CurrentCount));
    }

    [GameDataFact]
    public async Task The_next_story_step_is_not_added_twice()
    {
        if (TestServer.Quests.Get(StoryQuests.MoveThenPhase) is null) return;

        await _server.AddQuestAsync(_characterId, StoryQuests.MoveThenPhase);
        await _server.AddQuestAsync(_characterId, StoryQuests.AfterMoveThenPhase, QuestState.InProgress, 1);

        var result = await CompleteAsync(StoryQuests.MoveThenPhase);

        Assert.Null(result!.Next);
        var next = await _server.QuestAsync(_characterId, StoryQuests.AfterMoveThenPhase);
        Assert.Equal(1, next!.CurrentCount);
    }

    [GameDataFact]
    public async Task A_quest_the_character_does_not_have_cannot_be_completed()
    {
        if (TestServer.Quests.Get(StoryQuests.MoveThenPhase) is null) return;

        var result = await CompleteAsync(StoryQuests.MoveThenPhase);

        Assert.Null(result);
        Assert.Null(await _server.QuestAsync(_characterId, StoryQuests.AfterMoveThenPhase));
        Assert.Equal(0L, (await _server.CharacterAsync(_characterId)).Exp);
    }
}
