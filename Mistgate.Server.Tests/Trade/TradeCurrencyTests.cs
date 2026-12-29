using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Domain.Trade;
using Mistgate.Game.Costs;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Trade;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Trade;

/// <summary>
/// The exchange through its handlers: listings are priced, and bought, only in a currency the MONEY table lets the
/// exchange use (Policy_Trade 2).
/// </summary>
public sealed class TradeCurrencyTests : IAsyncLifetime
{
    /// <summary>ITEM 501100011: stackable and tradable.</summary>
    private const int Tradable = 501100011;

    /// <summary>MONEY 3: Policy_Trade 2.</summary>
    private const int TradeCurrency = 3;

    private TestServer _server = null!;
    private long _seller;
    private long _buyer;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _seller = await _server.CreateCharacterAsync();
        _buyer = await _server.CreateCharacterAsync();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static bool TablesLoaded() => TestServer.Data.Table("MONEY").Find("MoneyId", TradeCurrency) is not null;

    private Task<long> SeedStackAsync(int count)
    {
        return _server.WithDbAsync(async db =>
        {
            var item = new InventoryItem { CharacterId = _seller, ItemIndex = Tradable, StackCount = count };
            db.Items.Add(item);
            await db.SaveChangesAsync();

            return item.Id;
        });
    }

    private Task SeedMoneyAsync(long characterId, int costType, long amount)
    {
        return _server.WithDbAsync(db =>
        {
            db.Currencies.Add(new CharacterCurrency { CharacterId = characterId, CostSubType = costType, Amount = amount });

            return db.SaveChangesAsync();
        });
    }

    private Task<long> MoneyAsync(long characterId, int costType)
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == characterId && currency.CostSubType == costType)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    private async Task<int> RegisterAsync(long itemUid, int costType)
    {
        var client = _server.Connect(_seller);
        await client.SendAsync<RegisterTradeItemHandler>(new CLIENT_GAME_REGISTER_TRADE_ITEM
        {
            ItemUid = (ulong)itemUid,
            StackCount = 1,
            CostInfo = new _cost_info { CostSubType = costType, CurrentValue = 100 },
        });

        return client.Received<GAME_CLIENT_REGISTER_TRADE_ITEM>(PacketType.GameClientRegisterTradeItem).Single().Result;
    }

    [GameDataTheory]
    [InlineData(MoneyId.Copper)]
    [InlineData(MoneyId.Darksteel)]
    [InlineData(Tradable)]
    [InlineData(999)]
    public async Task A_listing_priced_in_a_currency_the_exchange_does_not_use_is_refused(int costType)
    {
        if (!TablesLoaded()) return;

        var stack = await SeedStackAsync(5);

        Assert.Equal((int)PacketError.TradeWrongSellCostType, await RegisterAsync(stack, costType));
        Assert.Equal(0, await _server.WithDbAsync(db => db.Set<TradeListing>().CountAsync()));
    }

    [GameDataFact]
    public async Task A_listing_priced_in_an_exchange_currency_is_registered()
    {
        if (!TablesLoaded()) return;

        var stack = await SeedStackAsync(5);

        Assert.Equal(0, await RegisterAsync(stack, TradeCurrency));
    }

    [GameDataFact]
    public async Task A_stored_listing_in_a_currency_the_exchange_does_not_use_cannot_be_bought()
    {
        if (!TablesLoaded()) return;

        await SeedMoneyAsync(_buyer, MoneyId.Copper, 1000);
        var listingId = await _server.WithDbAsync(async db =>
        {
            var listing = new TradeListing
            {
                SellerId = _seller,
                ItemIndex = Tradable,
                StackCount = 1,
                CostType = MoneyId.Copper,
                Price = 1,
                State = TradeListingState.OnSale,
            };
            db.Set<TradeListing>().Add(listing);
            await db.SaveChangesAsync();

            return listing.Id;
        });

        var buyer = _server.Connect(_buyer);
        await buyer.SendAsync<PurchaseTradeItemHandler>(new CLIENT_GAME_PURCHASE_TRADE_ITEM { TradeUid = (ulong)listingId });

        var reply = buyer.Received<GAME_CLIENT_PURCHASE_TRADE_ITEM>(PacketType.GameClientPurchaseTradeItem).Single();
        Assert.NotEqual(0, reply.Result);
        Assert.Equal(1000, await MoneyAsync(_buyer, MoneyId.Copper));
        Assert.Equal(0, await _server.WithDbAsync(db => db.Items.CountAsync(item => item.CharacterId == _buyer)));
    }
}
