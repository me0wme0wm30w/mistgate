using Mistgate.Domain.Growth;
using Mistgate.Game.Costs;
using Mistgate.Game.Items.Transcendence;
using Mistgate.Game.Stats;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Pet;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Spirit treasure special enhancement through CLIENT_GAME_PET_ITEM_TRANCE, on the epic treasure 1702200063 (trance
/// group 417) worn by deck spirit 101. Step 1 (ITEM_TRANSCENDENCE_DEFINE row 29) costs 500000 darksteel, 1 of money 23
/// and one epic special enhancement stone (use id 502700003); the optional booster (use id 502800003) adds 10000. Rates
/// out of 100000: success below 50000, great failure for the next 20000, failure above. Step 1 gives status 93 +157
/// (ITEM_SP_TREASURE_TRANCE); step 7 is the group's last. Play-data counters 100261/100262/100263 count attempts,
/// successes and failures.
/// </summary>
public sealed class SpiritTreasureTranceTests : IAsyncLifetime
{
    private const int Spirit = 101;
    private const int Treasure = 1702200063;
    private const int Stone = 502720003;
    private const int Booster = 502820003;
    private const int TreasureShard = 901101008;
    private const int TreasureStatus = 93;
    private const int StepOneValue = 157;
    private const int MoneyTwentyThree = 23;

    private const int Attempts = 100261;
    private const int Successes = 100262;
    private const int Failures = 100263;

    private GrowthTestBed _bed = null!;
    private long _treasure;

    public async Task InitializeAsync()
    {
        _bed = await GrowthTestBed.StartAsync();
        _treasure = await _bed.SeedItemAsync(Treasure);
        await _bed.SeedDeckSpiritWearingAsync(Spirit, _treasure);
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

    private async Task<GAME_CLIENT_PET_ITEM_TRANCE> TranceAsync(bool booster = false, int slot = 1)
    {
        var request = new CLIENT_GAME_PET_ITEM_TRANCE
        {
            PetTid = Spirit,
            SlotId = slot,
            TranceItemUid = (ulong)_treasure,
            UseItemAddRate = booster,
        };

        _bed.Client.ClearSent();
        await _bed.Client.SendAsync<PetItemTranceHandler>(request);

        return Assert.Single(_bed.Client.Received<GAME_CLIENT_PET_ITEM_TRANCE>(PacketType.GameClientPetItemTrance));
    }

    private async Task<long> TreasureStatAsync()
    {
        long value = 0;

        await _bed.Client.RunAsync<CharacterStatsService>(async (stats, _) =>
        {
            value = (await stats.ComputeAsync(_bed.CharacterId))!.Get(TreasureStatus);
        });

        return value;
    }

    [GameDataFact]
    public async Task A_success_raises_the_step_pays_the_price_counts_and_adds_the_step_stats()
    {
        await PayableAsync();
        var statBefore = await TreasureStatAsync();
        _bed.Script(0.0);

        var reply = await TranceAsync();

        Assert.Equal(0u, reply.Result);
        Assert.Equal((uint)TranscendenceResult.Success, reply.TranceResult);
        Assert.Equal(1, reply.TranceIteminfo.TranceStep);
        Assert.Equal(1, (await _bed.ItemAsync(_treasure))!.TranceStep);

        Assert.Equal(1, await _bed.CountItemAsync(Stone));
        Assert.Equal(500000, await _bed.CurrencyAsync(MoneyId.Darksteel));
        Assert.Equal(1, await _bed.CurrencyAsync(MoneyTwentyThree));

        Assert.Equal(statBefore + StepOneValue, await TreasureStatAsync());
        Assert.Equal(1, await _bed.PlayDataAsync(Attempts));
        Assert.Equal(1, await _bed.PlayDataAsync(Successes));
        Assert.Equal(0, await _bed.PlayDataAsync(Failures));
    }

    [GameDataFact]
    public async Task A_failure_keeps_the_treasure_as_it_was_but_still_costs_and_counts()
    {
        await PayableAsync();
        _bed.Script(0.8);

        var reply = await TranceAsync();

        Assert.Equal(0u, reply.Result);
        Assert.Equal((uint)TranscendenceResult.Failure, reply.TranceResult);
        Assert.Equal(0, (await _bed.ItemAsync(_treasure))!.TranceStep);
        Assert.Equal(1, await _bed.CountItemAsync(Stone));
        Assert.Equal(1, await _bed.PlayDataAsync(Attempts));
        Assert.Equal(1, await _bed.PlayDataAsync(Failures));
    }

    [GameDataFact]
    public async Task A_great_failure_destroys_the_treasure_frees_its_slot_and_leaves_pieces()
    {
        await PayableAsync();

        // The outcome roll lands in the destroy band; every piece roll then hits, at its minimum count.
        _bed.Script(0.6, 0.0);

        var reply = await TranceAsync();

        Assert.Equal(0u, reply.Result);
        Assert.Equal((uint)TranscendenceResult.GreatFailure, reply.TranceResult);
        Assert.Equal((ulong)_treasure, reply.BreakItemUid);
        Assert.Null(await _bed.ItemAsync(_treasure));
        Assert.Empty(await _bed.BindingsAsync(BindingKind.PetEquip));

        Assert.Equal(4, await _bed.CountItemAsync(TreasureShard));
        Assert.Contains(reply.BreakPiecesItems, piece => piece.ItemIndex == TreasureShard);
        Assert.Equal(1, await _bed.PlayDataAsync(Attempts));
        Assert.Equal(1, await _bed.PlayDataAsync(Failures));
        Assert.Equal(0, await _bed.PlayDataAsync(Successes));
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
        Assert.Equal(0, (await _bed.ItemAsync(_treasure))!.TranceStep);
        Assert.Equal(0, await _bed.PlayDataAsync(Attempts));
    }

    [GameDataFact]
    public async Task A_treasure_at_the_last_step_cannot_go_further()
    {
        await _bed.Server.WithDbAsync(async db =>
        {
            var item = await db.Items.FindAsync(_treasure);
            item!.TranceStep = 7;
            await db.SaveChangesAsync();
        });
        await PayableAsync();

        var reply = await TranceAsync();

        Assert.Equal((uint)PacketError.ItemTranceItemMaxLevel, reply.Result);
        Assert.Equal(2, await _bed.CountItemAsync(Stone));
        Assert.Equal(0, await _bed.PlayDataAsync(Attempts));
    }

    [GameDataFact]
    public async Task The_stone_stack_the_client_names_is_used_first()
    {
        var olderStack = await _bed.SeedItemAsync(Stone);
        var namedStack = await _bed.SeedItemAsync(Stone);
        await _bed.SeedCurrencyAsync(MoneyId.Darksteel, 1000000);
        await _bed.SeedCurrencyAsync(MoneyTwentyThree, 2);
        _bed.Script(0.0);

        var request = new CLIENT_GAME_PET_ITEM_TRANCE
        {
            PetTid = Spirit,
            SlotId = 1,
            TranceItemUid = (ulong)_treasure,
            MaterialItemuid = (ulong)namedStack,
        };
        await _bed.Client.SendAsync<PetItemTranceHandler>(request);

        Assert.Null(await _bed.ItemAsync(namedStack));
        Assert.NotNull(await _bed.ItemAsync(olderStack));
    }

    [GameDataFact]
    public async Task A_treasure_not_in_the_named_slot_is_refused()
    {
        await PayableAsync();

        var reply = await TranceAsync(slot: 2);

        Assert.Equal((uint)PacketError.ItemNotExistsTranceItem, reply.Result);
    }
}
