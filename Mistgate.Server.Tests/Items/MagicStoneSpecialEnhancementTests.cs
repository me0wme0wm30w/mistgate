using Mistgate.Domain.Growth;
using Mistgate.Game.Costs;
using Mistgate.Game.Items.Transcendence;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Item;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Magic stone special enhancement through CLIENT_GAME_MAGICSTONE_TRANCE_ITEM, on magic stone 801200004 (epic, tier 1,
/// trance group 408) slotted in magic stone slot 1. Step 1 (ITEM_TRANSCENDENCE_DEFINE row 1) costs 500000 darksteel,
/// 1 of money 23 and one epic special enhancement stone (use id 502700003); the booster (use id 502800003) adds 10000.
/// Success below 50000, great failure for the next 20000, failure above. Step 1 adds 60 to status 1
/// (ITEM_MAGICSTONE_TRANCE). Play-data counters 100231/100232/100233 count attempts, successes and failures.
/// </summary>
public sealed class MagicStoneSpecialEnhancementTests : IAsyncLifetime
{
    private const int MagicStone = 801200004;
    private const int SpiritTreasure = 1702200063;
    private const int Stone = 502720003;
    private const int Booster = 502820003;
    private const int TreasureShard = 901101008;
    private const int MoneyTwentyThree = 23;
    private const int Status = 1;
    private const int StepOneValue = 60;

    private const int Attempts = 100231;
    private const int Successes = 100232;
    private const int Failures = 100233;

    private GrowthTestBed _bed = null!;
    private long _magicStone;

    public async Task InitializeAsync()
    {
        _bed = await GrowthTestBed.StartAsync();
        _magicStone = await _bed.SeedItemAsync(MagicStone);
        await _bed.SeedSlotAsync(BindingKind.MagicStone, 0, 1, _magicStone);
    }

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    private async Task PayableAsync(bool booster = false)
    {
        await _bed.SeedItemAsync(Stone, count: 2);
        await _bed.SeedCurrencyAsync(MoneyId.Darksteel, 1000000);
        await _bed.SeedCurrencyAsync(MoneyTwentyThree, 2);

        if (booster)
        {
            await _bed.SeedItemAsync(Booster);
        }
    }

    private async Task<GAME_CLIENT_MAGICSTONE_TRANCE_ITEM> TranceAsync(long? itemUid = null, bool booster = false)
    {
        var request = new CLIENT_GAME_MAGICSTONE_TRANCE_ITEM
        {
            TranceItemuid = (ulong)(itemUid ?? _magicStone),
            UseItemAddRate = booster,
        };

        _bed.Client.ClearSent();
        await _bed.Client.SendAsync<MagicstoneTranceItemHandler>(request);

        var replies = _bed.Client.Received<GAME_CLIENT_MAGICSTONE_TRANCE_ITEM>(PacketType.GameClientMagicstoneTranceItem);

        return Assert.Single(replies);
    }

    [GameDataFact]
    public async Task A_success_raises_the_step_pays_the_price_counts_and_adds_the_step_stats()
    {
        await PayableAsync();
        var statBefore = await _bed.StatusAsync(Status);
        _bed.Script(0.0);

        var reply = await TranceAsync();

        Assert.Equal(0u, reply.Result);
        Assert.Equal((uint)TranscendenceResult.Success, reply.TranceResult);
        Assert.Equal(1, (await _bed.ItemAsync(_magicStone))!.TranceStep);
        Assert.Equal(1, await _bed.CountItemAsync(Stone));
        Assert.Equal(500000, await _bed.CurrencyAsync(MoneyId.Darksteel));
        Assert.Equal(1, await _bed.CurrencyAsync(MoneyTwentyThree));

        Assert.Equal(statBefore + StepOneValue, await _bed.StatusAsync(Status));
        Assert.Equal(1, await _bed.PlayDataAsync(Attempts));
        Assert.Equal(1, await _bed.PlayDataAsync(Successes));
    }

    [GameDataFact]
    public async Task A_failure_keeps_the_magic_stone_and_still_costs_and_counts()
    {
        await PayableAsync();
        _bed.Script(0.8);

        var reply = await TranceAsync();

        Assert.Equal(0u, reply.Result);
        Assert.Equal((uint)TranscendenceResult.Failure, reply.TranceResult);
        Assert.Equal(0, (await _bed.ItemAsync(_magicStone))!.TranceStep);
        Assert.Equal(1, await _bed.CountItemAsync(Stone));
        Assert.Equal(1, await _bed.PlayDataAsync(Attempts));
        Assert.Equal(1, await _bed.PlayDataAsync(Failures));
    }

    [GameDataFact]
    public async Task A_great_failure_destroys_the_magic_stone_frees_its_slot_and_leaves_pieces()
    {
        await PayableAsync();
        _bed.Script(0.6, 0.0);

        var reply = await TranceAsync();

        Assert.Equal((uint)TranscendenceResult.GreatFailure, reply.TranceResult);
        Assert.Equal((ulong)_magicStone, reply.BreakItemUid);
        Assert.Null(await _bed.ItemAsync(_magicStone));
        Assert.Empty(await _bed.BindingsAsync(BindingKind.MagicStone));
        Assert.Equal(4, await _bed.CountItemAsync(TreasureShard));
        Assert.Contains(reply.BreakPiecesItems, piece => piece.ItemIndex == TreasureShard);
        Assert.Equal(1, await _bed.PlayDataAsync(Failures));
    }

    [GameDataFact]
    public async Task The_booster_is_used_up_and_turns_a_roll_above_the_base_rate_into_a_success()
    {
        await PayableAsync(booster: true);
        _bed.Script(0.55);

        var reply = await TranceAsync(booster: true);

        Assert.Equal((uint)TranscendenceResult.Success, reply.TranceResult);
        Assert.Equal(0, await _bed.CountItemAsync(Booster));
    }

    [GameDataFact]
    public async Task Without_the_stone_nothing_is_paid_and_nothing_counts()
    {
        await _bed.SeedCurrencyAsync(MoneyId.Darksteel, 1000000);
        await _bed.SeedCurrencyAsync(MoneyTwentyThree, 2);
        _bed.Script(0.0);

        var reply = await TranceAsync();

        Assert.Equal((uint)PacketError.ItemSmallMaterialCount, reply.Result);
        Assert.Equal(1000000, await _bed.CurrencyAsync(MoneyId.Darksteel));
        Assert.Equal(0, (await _bed.ItemAsync(_magicStone))!.TranceStep);
        Assert.Equal(0, await _bed.PlayDataAsync(Attempts));
    }

    [GameDataFact]
    public async Task A_magic_stone_at_the_last_step_cannot_go_further()
    {
        await _bed.SetTranceStepAsync(_magicStone, 7);
        await PayableAsync();

        var reply = await TranceAsync();

        Assert.Equal((uint)PacketError.ItemTranceItemMaxLevel, reply.Result);
        Assert.Equal(2, await _bed.CountItemAsync(Stone));
        Assert.Equal(0, await _bed.PlayDataAsync(Attempts));
    }

    [GameDataFact]
    public async Task Another_kind_of_item_is_refused()
    {
        var treasure = await _bed.SeedItemAsync(SpiritTreasure);
        await PayableAsync();

        var reply = await TranceAsync(treasure);

        Assert.Equal((uint)PacketError.ItemNotMagicstoneTranceItem, reply.Result);
        Assert.Equal(2, await _bed.CountItemAsync(Stone));
    }
}
