using Mistgate.Domain.Characters;
using Mistgate.Domain.Content;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Shop;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Receiving a cash-bag entry (CLIENT_GAME_RECEIVE_CASHBAG_ITEM, no reply of its own) pushes the item it gives as an
/// item update, so an item the bag did not hold yet appears at once, with its uid.
/// </summary>
public sealed class CashbagReceivePushTests : IAsyncLifetime
{
    private const long PayId = 77;

    /// <summary>UI_SHOP_GOODS 1000024: one 612200001 for 10 of money 4, no limit.</summary>
    private const long GoodsId = 1000024;

    private const int RewardItem = 612200001;
    private const int MoneyId = 4;
    private const long Price = 10;

    private GrowthTestBed _bed = null!;

    public async Task InitializeAsync() => _bed = await GrowthTestBed.StartAsync();

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    private static bool TablesLoaded() => TestServer.Data.Table("UI_SHOP_GOODS").Find("GoodsId", GoodsId) is not null;

    [GameDataFact]
    public async Task A_received_entry_pushes_its_new_item_as_an_item_update()
    {
        if (!TablesLoaded()) return;

        await _bed.Server.WithDbAsync(db =>
        {
            db.Set<ContentProgress>().Add(new ContentProgress
            {
                CharacterId = _bed.CharacterId,
                Kind = ContentKinds.Cashbag,
                Key = PayId,
                Value = GoodsId,
                Value2 = 1,
            });
            db.Currencies.Add(new CharacterCurrency { CharacterId = _bed.CharacterId, CostSubType = MoneyId, Amount = Price });

            return db.SaveChangesAsync();
        });
        Assert.Equal(0, await _bed.CountItemAsync(RewardItem));
        _bed.Client.ClearSent();

        await _bed.Client.SendAsync<ReceiveCashbagItemHandler>(new CLIENT_GAME_RECEIVE_CASHBAG_ITEM { GoodsId = (int)GoodsId });

        var pushed = _bed.Client.Received<GAME_CLIENT_NOTIFY_STAGE_CLEAR_UPDATE_ITEM>(PacketType.GameClientNotifyStageClearUpdateItem)
            .SelectMany(update => update.UpdateItems)
            .Single(item => item.ItemIndex == (uint)RewardItem);
        Assert.NotEqual(0ul, pushed.ItemUid);
        Assert.True(await _bed.CountItemAsync(RewardItem) > 0);
    }
}
