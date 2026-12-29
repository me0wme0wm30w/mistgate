using Mistgate.Game.Costs;
using Mistgate.Game.Items.Sublimation;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Item;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// The Altar of Sublimation through CLIENT_GAME_MAKE_LOFTY, on recipe 200 (ITEM_LOFTY_MATERIAL): three legendary tier-1
/// spirit treasures (17/2) -> a mythic spirit treasure of reward group 200, in stage 105002020, for 500000 darksteel and
/// 2 of money 23. Each material at special enhancement step 0 adds 800 / 100000 to the success rate, at step 7 28000.
/// Material 1702100102 (use id 1702000102) favours the mythic 1702000609 (ITEM_LOFTY_MATCHING). Play-data counter
/// 30005 counts the recipe's attempts.
/// </summary>
public sealed class SublimationTests : IAsyncLifetime
{
    private const int Recipe = 200;
    private const int AltarStage = 105002020;
    private const int Treasure = 1702100102;
    private const int EpicTreasure = 1702100063;
    private const int FavouredReward = 1702000609;
    private const int RecipeAttempts = 30005;
    private const int MoneyTwentyThree = 23;
    private const long DarksteelCost = 500000;

    private GrowthTestBed _bed = null!;

    public async Task InitializeAsync()
    {
        _bed = await GrowthTestBed.StartAsync();
    }

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    private async Task<long[]> SeedMaterialsAsync(int tranceStep = 0, int itemIndex = Treasure)
    {
        return
        [
            await _bed.SeedItemAsync(itemIndex, tranceStep: tranceStep),
            await _bed.SeedItemAsync(itemIndex, tranceStep: tranceStep),
            await _bed.SeedItemAsync(itemIndex, tranceStep: tranceStep),
        ];
    }

    private async Task PayableAtTheAltarAsync()
    {
        await _bed.SeedCurrencyAsync(MoneyId.Darksteel, DarksteelCost);
        await _bed.SeedCurrencyAsync(MoneyTwentyThree, 2);
        await _bed.Client.EnterWorldAsync(AltarStage, 0, 0);
    }

    private async Task<GAME_CLIENT_MAKE_LOFTY> SublimateAsync(params long[] materials)
    {
        var request = new CLIENT_GAME_MAKE_LOFTY { LoftyId = Recipe };
        request.MaterialItemList.AddRange(materials.Select(uid => new _use_item { ItemUid = (ulong)uid, Count = 1 }));

        _bed.Client.ClearSent();
        await _bed.Client.SendAsync<MakeLoftyHandler>(request);

        return Assert.Single(_bed.Client.Received<GAME_CLIENT_MAKE_LOFTY>(PacketType.GameClientMakeLofty));
    }

    [GameDataFact]
    public async Task A_success_uses_up_all_three_materials_and_the_price_and_grants_a_mythic_treasure()
    {
        var materials = await SeedMaterialsAsync();
        await PayableAtTheAltarAsync();
        _bed.Script(0.0);

        var reply = await SublimateAsync(materials);

        Assert.Equal(0, reply.Result);
        Assert.Equal((int)SublimationResult.Success, reply.LoftyResult);
        foreach (var material in materials)
        {
            Assert.Null(await _bed.ItemAsync(material));
        }

        var reward = await _bed.ItemAsync((long)reply.LoftyItemUid);
        Assert.NotNull(reward);
        var definition = TestServer.Data.Table("ITEM").Find("ItemId", reward.ItemIndex)!;
        Assert.Equal(6, definition.Int("Grade"));
        Assert.Equal(17, definition.Int("MainType"));
        Assert.Equal(0, definition.Int("TradeType"));

        Assert.Equal(0, await _bed.CurrencyAsync(MoneyId.Darksteel));
        Assert.Equal(0, await _bed.CurrencyAsync(MoneyTwentyThree));
        Assert.Equal(1, await _bed.PlayDataAsync(RecipeAttempts));
        Assert.Contains(reply.UpdateItems, item => item.ItemUid == reply.LoftyItemUid);
    }

    [GameDataFact]
    public async Task A_failure_takes_the_side_materials_and_the_price_and_returns_the_center_material_unchanged()
    {
        var materials = await SeedMaterialsAsync(tranceStep: 3);
        await PayableAtTheAltarAsync();
        _bed.Script(0.99);

        var reply = await SublimateAsync(materials);

        Assert.Equal(0, reply.Result);
        Assert.Equal((int)SublimationResult.Failure, reply.LoftyResult);
        Assert.Equal((ulong)materials[SublimationService.CenterSlot], reply.LoftyItemUid);

        var center = await _bed.ItemAsync(materials[SublimationService.CenterSlot]);
        Assert.NotNull(center);
        Assert.Equal(3, center.TranceStep);
        Assert.Equal(Treasure, center.ItemIndex);
        Assert.Null(await _bed.ItemAsync(materials[0]));
        Assert.Null(await _bed.ItemAsync(materials[2]));

        Assert.Equal(0, await _bed.CurrencyAsync(MoneyId.Darksteel));
        Assert.Equal(1, await _bed.PlayDataAsync(RecipeAttempts));
    }

    [GameDataTheory]
    [InlineData(0, false)]
    [InlineData(7, true)]
    public async Task The_success_rate_is_the_sum_of_the_materials_rates_by_special_enhancement_step(int step, bool succeeds)
    {
        var materials = await SeedMaterialsAsync(tranceStep: step);
        await PayableAtTheAltarAsync();

        // 0.8 of the range: above 3 x 800 (step 0), below 3 x 28000 (step 7).
        _bed.Script(0.8, 0.0);

        var reply = await SublimateAsync(materials);

        var expected = succeeds ? SublimationResult.Success : SublimationResult.Failure;
        Assert.Equal((int)expected, reply.LoftyResult);
    }

    [GameDataFact]
    public async Task Matching_materials_raise_the_weight_of_their_mythic_counterpart()
    {
        var rewards = _bed.Server.Get<SublimationRegistry>().Rewards(Recipe);
        long Weight(SublimationReward reward) =>
            reward.Weight + (reward.UseId == FavouredReward ? 3 * reward.MatchBonus : 0);

        var total = rewards.Sum(Weight);
        var bandEnd = rewards.TakeWhile(reward => reward.UseId != FavouredReward).Sum(Weight)
            + Weight(rewards.Single(reward => reward.UseId == FavouredReward));

        var materials = await SeedMaterialsAsync();
        await PayableAtTheAltarAsync();

        // The success roll, then the reward roll at the last value of the boosted band (beyond the unboosted one).
        _bed.Script(0.0, (bandEnd - 0.5) / total);

        var reply = await SublimateAsync(materials);

        var reward = await _bed.ItemAsync((long)reply.LoftyItemUid);
        var useId = TestServer.Data.Table("ITEM").Find("ItemId", reward!.ItemIndex)!.Int("UseId");
        Assert.Equal(FavouredReward, useId);
    }

    [GameDataFact]
    public async Task Without_the_price_nothing_is_used_up_and_nothing_counts()
    {
        var materials = await SeedMaterialsAsync();
        await _bed.Client.EnterWorldAsync(AltarStage, 0, 0);
        _bed.Script(0.0);

        var reply = await SublimateAsync(materials);

        Assert.Equal((int)PacketError.ItemSmallCostValue, reply.Result);
        foreach (var material in materials)
        {
            Assert.NotNull(await _bed.ItemAsync(material));
        }

        Assert.Equal(0, await _bed.PlayDataAsync(RecipeAttempts));
    }

    [GameDataFact]
    public async Task Materials_of_another_grade_are_refused()
    {
        var materials = await SeedMaterialsAsync(itemIndex: EpicTreasure);
        await PayableAtTheAltarAsync();

        var reply = await SublimateAsync(materials);

        Assert.Equal((int)PacketError.ItemMaterialGradeError, reply.Result);
        Assert.Equal(DarksteelCost, await _bed.CurrencyAsync(MoneyId.Darksteel));
    }

    [GameDataFact]
    public async Task Two_materials_are_not_enough()
    {
        var materials = await SeedMaterialsAsync();
        await PayableAtTheAltarAsync();

        var reply = await SublimateAsync(materials[0], materials[1]);

        Assert.Equal((int)PacketError.ItemDiffMaterialCount, reply.Result);
    }

    [GameDataFact]
    public async Task A_spirit_treasure_worn_by_a_spirit_cannot_be_a_material()
    {
        var materials = await SeedMaterialsAsync();
        await _bed.SeedDeckSpiritWearingAsync(101, materials[0]);
        await PayableAtTheAltarAsync();

        var reply = await SublimateAsync(materials);

        Assert.Equal((int)PacketError.ItemEquipNotUseMeterial, reply.Result);
    }

    [GameDataFact]
    public async Task The_altar_only_works_in_its_stage()
    {
        var materials = await SeedMaterialsAsync();
        await _bed.SeedCurrencyAsync(MoneyId.Darksteel, DarksteelCost);
        await _bed.SeedCurrencyAsync(MoneyTwentyThree, 2);

        var reply = await SublimateAsync(materials);

        Assert.Equal((int)PacketError.ItemCannotMakeLoftyStage, reply.Result);
        Assert.Equal(0, await _bed.PlayDataAsync(RecipeAttempts));
    }
}
