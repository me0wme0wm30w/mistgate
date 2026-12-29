using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Game.Costs;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Gacha;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Shops;

/// <summary>Gacha pulls through the handler: a pull is paid with the row's own ticket or currency, never for free.</summary>
public sealed class GachaPullTests : IAsyncLifetime
{
    /// <summary>GACHA_INFO GachaType 3: ticket 602200601, or 120 gold (MoneyId 4) a pull.</summary>
    private const int GoldGacha = 3;

    /// <summary>GACHA_INFO GachaType 100: no ticket, no price, no free pulls.</summary>
    private const int UnpricedGacha = 100;

    private TestServer _server = null!;
    private long _characterId;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync(level: 60);
        _client = _server.Connect(_characterId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static bool TablesLoaded() => TestServer.Data.Table("GACHA_INFO").Rows.Any(row => row.Int("GachaType") == UnpricedGacha);

    private Task SeedMoneyAsync(int costType, long amount)
    {
        return _server.WithDbAsync(db =>
        {
            db.Currencies.Add(new CharacterCurrency { CharacterId = _characterId, CostSubType = costType, Amount = amount });

            return db.SaveChangesAsync();
        });
    }

    private Task<long> MoneyAsync(int costType)
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == _characterId && currency.CostSubType == costType)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    private Task<int> ItemCountAsync() => _server.WithDbAsync(db => db.Items.CountAsync(item => item.CharacterId == _characterId));

    private async Task<int> PullAsync(uint gachaType, uint moneyType)
    {
        _client.ClearSent();
        await _client.SendAsync<GachaPullHandler>(new CLIENT_GAME_GACHA_PULL { GachaType = gachaType, MoneyType = moneyType });

        return _client.Received<GAME_CLIENT_GACHA_PULL>(PacketType.GameClientGachaPull).Single().Result;
    }

    [GameDataFact]
    public async Task A_pull_cannot_be_paid_in_a_currency_the_gacha_does_not_take()
    {
        if (!TablesLoaded()) return;

        await SeedMoneyAsync(MoneyId.Copper, 1_000_000);

        var result = await PullAsync(GoldGacha, MoneyId.Copper);

        Assert.NotEqual(0, result);
        Assert.Equal(1_000_000, await MoneyAsync(MoneyId.Copper));
        Assert.Equal(0, await ItemCountAsync());
    }

    [GameDataTheory]
    [InlineData(0u)]
    [InlineData((uint)MoneyId.Gold)]
    public async Task A_pull_is_paid_in_the_gachas_own_currency(uint moneyType)
    {
        if (!TablesLoaded()) return;

        await SeedMoneyAsync(MoneyId.Gold, 1000);

        Assert.Equal(0, await PullAsync(GoldGacha, moneyType));
        Assert.Equal(880, await MoneyAsync(MoneyId.Gold));
        Assert.True(await ItemCountAsync() > 0);
    }

    [GameDataTheory]
    [InlineData(0u)]
    [InlineData((uint)MoneyId.Copper)]
    public async Task A_gacha_without_ticket_or_price_gives_nothing(uint moneyType)
    {
        if (!TablesLoaded()) return;

        await SeedMoneyAsync(MoneyId.Copper, 1_000_000);

        Assert.NotEqual(0, await PullAsync(UnpricedGacha, moneyType));
        Assert.Equal(0, await ItemCountAsync());
        Assert.Equal(1_000_000, await MoneyAsync(MoneyId.Copper));
    }
}
