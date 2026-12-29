using Mistgate.Domain.Growth;
using Mistgate.Game.Costs;
using Mistgate.Game.Items.Transcendence;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Item;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Mystical piece special enhancement through CLIENT_GAME_MYSTICAL_PIECE_TRANCE_ITEM, on mystical piece 210110049 (epic,
/// trance group 421, status 1 = 1634) in the active mystical piece deck. Step 1 (ITEM_TRANSCENDENCE_DEFINE group 421)
/// costs 1000000 darksteel, 2 of money 23 and two epic special enhancement stones (use id 502700003); success below
/// 50000, great failure for the next 20000. Step 1 adds 245 to status 1 (ITEM_MYSTICALPIECE_TRANCE).
/// </summary>
public sealed class MysticalPieceSpecialEnhancementTests : IAsyncLifetime
{
    private const int MysticalPiece = 210110049;
    private const int Stone = 502720003;
    private const int TreasureShard = 901101008;
    private const int MoneyTwentyThree = 23;
    private const int Status = 1;
    private const int StepOneValue = 245;
    private const int Deck = 1;

    private GrowthTestBed _bed = null!;
    private long _piece;

    public async Task InitializeAsync()
    {
        _bed = await GrowthTestBed.StartAsync();
        _piece = await _bed.SeedItemAsync(MysticalPiece);
        await _bed.SeedSlotAsync(BindingKind.MysticalPieceDeck, Deck, 1, _piece, activeDeck: true);

        await _bed.SeedItemAsync(Stone, count: 3);
        await _bed.SeedCurrencyAsync(MoneyId.Darksteel, 2000000);
        await _bed.SeedCurrencyAsync(MoneyTwentyThree, 4);
    }

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    private async Task<GAME_CLIENT_MYSTICAL_PIECE_TRANCE_ITEM> TranceAsync()
    {
        var request = new CLIENT_GAME_MYSTICAL_PIECE_TRANCE_ITEM { TranceItemuid = (ulong)_piece };

        _bed.Client.ClearSent();
        await _bed.Client.SendAsync<MysticalPieceTranceItemHandler>(request);

        var replies = _bed.Client.Received<GAME_CLIENT_MYSTICAL_PIECE_TRANCE_ITEM>(
            PacketType.GameClientMysticalPieceTranceItem);

        return Assert.Single(replies);
    }

    [GameDataFact]
    public async Task A_success_raises_the_step_pays_the_price_and_adds_the_step_stats()
    {
        var statBefore = await _bed.StatusAsync(Status);
        _bed.Script(0.0);

        var reply = await TranceAsync();

        Assert.Equal(0u, reply.Result);
        Assert.Equal((uint)TranscendenceResult.Success, reply.TranceResult);
        Assert.Equal(1, (await _bed.ItemAsync(_piece))!.TranceStep);
        Assert.Equal(1, await _bed.CountItemAsync(Stone));
        Assert.Equal(1000000, await _bed.CurrencyAsync(MoneyId.Darksteel));
        Assert.Equal(2, await _bed.CurrencyAsync(MoneyTwentyThree));
        Assert.Equal(statBefore + StepOneValue, await _bed.StatusAsync(Status));
    }

    [GameDataFact]
    public async Task A_failure_keeps_the_piece_as_it_was()
    {
        _bed.Script(0.8);

        var reply = await TranceAsync();

        Assert.Equal((uint)TranscendenceResult.Failure, reply.TranceResult);
        Assert.Equal(0, (await _bed.ItemAsync(_piece))!.TranceStep);
        Assert.Equal(1, await _bed.CountItemAsync(Stone));
    }

    [GameDataFact]
    public async Task A_great_failure_destroys_the_piece_takes_it_out_of_its_deck_and_leaves_pieces()
    {
        _bed.Script(0.6, 0.0);

        var reply = await TranceAsync();

        Assert.Equal((uint)TranscendenceResult.GreatFailure, reply.TranceResult);
        Assert.Equal((ulong)_piece, reply.BreakItemUid);
        Assert.Null(await _bed.ItemAsync(_piece));
        Assert.Empty(await _bed.BindingsAsync(BindingKind.MysticalPieceDeck));
        Assert.True(await _bed.CountItemAsync(TreasureShard) > 0);
    }

    [GameDataFact]
    public async Task A_piece_at_the_last_step_cannot_go_further()
    {
        await _bed.SetTranceStepAsync(_piece, 7);

        var reply = await TranceAsync();

        Assert.Equal((uint)PacketError.ItemTranceItemMaxLevel, reply.Result);
        Assert.Equal(3, await _bed.CountItemAsync(Stone));
    }
}
