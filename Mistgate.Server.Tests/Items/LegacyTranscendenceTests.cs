using Mistgate.Domain.Growth;
using Mistgate.Game.Costs;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Item;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// The general special enhancement request CLIENT_GAME_TRANSCENDENCE_ITEM follows the same rated rules as the per-kind
/// requests (the kind comes from the item): magic stone 801200004 (group 408) step 1 costs 500000 darksteel, 1 of money
/// 23 and one epic stone (use id 502700003); success below 50000, great failure for the next 20000. The request has no
/// booster flag, so no booster is ever used, and its material uid can only name the stone stack.
/// </summary>
public sealed class LegacyTranscendenceTests : IAsyncLifetime
{
    private const int MagicStone = 801200004;
    private const int Stone = 502720003;
    private const int Junk = 501100011;
    private const int MoneyTwentyThree = 23;

    private GrowthTestBed _bed = null!;
    private long _magicStone;

    public async Task InitializeAsync()
    {
        _bed = await GrowthTestBed.StartAsync();
        _magicStone = await _bed.SeedItemAsync(MagicStone);
        await _bed.SeedSlotAsync(BindingKind.MagicStone, 0, 1, _magicStone);
        await _bed.SeedItemAsync(Stone, count: 2);
        await _bed.SeedCurrencyAsync(MoneyId.Darksteel, 1000000);
        await _bed.SeedCurrencyAsync(MoneyTwentyThree, 2);
    }

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    private async Task<_packet_s_transcendence_item> TranscendAsync(long materialUid = 0)
    {
        var request = new _packet_c_transcendence_item
        {
            TranscendenceItemUid = (ulong)_magicStone,
            MaterialItemuid = (ulong)materialUid,
        };

        _bed.Client.ClearSent();
        await _bed.Client.SendAsync<TranscendenceItemHandler>(request);

        var replies = _bed.Client.Received<_packet_s_transcendence_item>(PacketType.GameClientTranscendenceItem);

        return Assert.Single(replies);
    }

    [GameDataFact]
    public async Task A_roll_in_the_destroy_band_destroys_the_item()
    {
        _bed.Script(0.6, 0.0);

        var reply = await TranscendAsync();

        Assert.Equal((ulong)_magicStone, reply.DelItemuid);
        Assert.Null(await _bed.ItemAsync(_magicStone));
        Assert.Empty(await _bed.BindingsAsync(BindingKind.MagicStone));
    }

    [GameDataFact]
    public async Task A_success_raises_the_step_and_reports_the_item()
    {
        _bed.Script(0.0);

        var reply = await TranscendAsync();

        Assert.Equal(1, reply.UpdateItem.TranceStep);
        Assert.Equal(1, (await _bed.ItemAsync(_magicStone))!.TranceStep);
        Assert.Equal(1, await _bed.CountItemAsync(Stone));
    }

    [GameDataFact]
    public async Task A_material_that_is_not_the_stone_is_refused_and_kept()
    {
        var junk = await _bed.SeedItemAsync(Junk, count: 5);
        _bed.Script(0.0);

        await TranscendAsync(junk);

        Assert.Equal(5, (await _bed.ItemAsync(junk))!.StackCount);
        Assert.Equal(0, (await _bed.ItemAsync(_magicStone))!.TranceStep);
        Assert.Equal(2, await _bed.CountItemAsync(Stone));
    }

    [GameDataFact]
    public async Task A_locked_item_is_not_enhanced()
    {
        await _bed.Server.WithDbAsync(async db =>
        {
            var item = await db.Items.FindAsync(_magicStone);
            item!.IsLocked = true;
            await db.SaveChangesAsync();
        });
        _bed.Script(0.0);

        await TranscendAsync();

        Assert.Equal(0, (await _bed.ItemAsync(_magicStone))!.TranceStep);
        Assert.Equal(2, await _bed.CountItemAsync(Stone));
    }
}
