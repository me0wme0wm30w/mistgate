using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Game.Costs;
using Mistgate.Game.Items;
using Mistgate.Game.Rewards;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Paying costs: RewardService.SpendAsync (one money or item cost), CharacterCostService.TryPayAsync (materials and
/// money, all or nothing) and the multi-currency charge of ItemOpsService.
/// </summary>
public sealed class CostSpendingTests : IAsyncLifetime
{
    /// <summary>ITEM 501100011: stackable.</summary>
    private const int Stackable = 501100011;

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

    private static bool TablesLoaded() => TestServer.Data.Table("ITEM").Find("ItemId", Stackable) is not null;

    private Task<long> SeedStackAsync(int count)
    {
        return _server.WithDbAsync(async db =>
        {
            var item = new InventoryItem { CharacterId = _characterId, ItemIndex = Stackable, StackCount = count };
            db.Items.Add(item);
            await db.SaveChangesAsync();

            return item.Id;
        });
    }

    private Task SeedMoneyAsync(int costType, long amount)
    {
        return _server.WithDbAsync(db =>
        {
            db.Currencies.Add(new CharacterCurrency { CharacterId = _characterId, CostSubType = costType, Amount = amount });

            return db.SaveChangesAsync();
        });
    }

    private Task<Dictionary<long, int>> StacksAsync()
    {
        return _server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == _characterId)
            .ToDictionaryAsync(item => item.Id, item => item.StackCount));
    }

    private Task<long> MoneyAsync(int costType)
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == _characterId && currency.CostSubType == costType)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    private async Task<bool> SpendAsync(long id, long amount)
    {
        var spent = false;

        await _client.RunAsync<RewardService>(async (rewards, _) =>
        {
            spent = await rewards.SpendAsync(_characterId, id, amount, new RewardBag());
            await rewards.SaveAsync();
        });

        return spent;
    }

    private async Task<bool> PayAsync(IEnumerable<(int UseId, int Count)> materials, IEnumerable<(int, long)> money)
    {
        var paid = false;

        await _client.RunAsync<CharacterCostService>(async (costs, ctx) =>
        {
            paid = await costs.TryPayAsync(_characterId, materials, money);
            await ctx.Services.GetRequiredService<InventoryService>().SaveAsync();
        });

        return paid;
    }

    [GameDataTheory]
    [InlineData(0, 10)]
    [InlineData(MoneyId.Copper, 0)]
    public async Task A_cost_of_nothing_is_always_paid(long id, long amount)
    {
        Assert.True(await SpendAsync(id, amount));
    }

    [GameDataTheory]
    [InlineData(MoneyId.Copper)]
    [InlineData(Stackable)]
    public async Task A_negative_cost_is_never_paid(long id)
    {
        await SeedMoneyAsync(MoneyId.Copper, 10);

        Assert.False(await SpendAsync(id, -5));
        Assert.Equal(10, await MoneyAsync(MoneyId.Copper));
    }

    [GameDataFact]
    public async Task Money_short_of_the_cost_is_not_spent()
    {
        await SeedMoneyAsync(MoneyId.Copper, 99);

        var spent = await SpendAsync(MoneyId.Copper, 100);

        Assert.False(spent);
        Assert.Equal(99, await MoneyAsync(MoneyId.Copper));
    }

    [GameDataFact]
    public async Task Items_short_of_the_cost_are_not_touched()
    {
        if (!TablesLoaded()) return;

        await SeedStackAsync(2);
        await SeedStackAsync(3);

        var spent = await SpendAsync(Stackable, 6);

        Assert.False(spent);
        Assert.Equal([2, 3], (await StacksAsync()).Values.Order());
    }

    [GameDataFact]
    public async Task An_item_cost_takes_the_smallest_stacks_first()
    {
        if (!TablesLoaded()) return;

        var big = await SeedStackAsync(10);
        await SeedStackAsync(2);

        var spent = await SpendAsync(Stackable, 5);

        Assert.True(spent);
        var left = Assert.Single(await StacksAsync());
        Assert.Equal((big, 7), (left.Key, left.Value));
    }

    [GameDataFact]
    public async Task Repeated_materials_are_summed_before_the_check()
    {
        if (!TablesLoaded()) return;

        await SeedStackAsync(5);

        var paid = await PayAsync([(Stackable, 3), (Stackable, 3)], []);

        Assert.False(paid);
        Assert.Equal(5, Assert.Single(await StacksAsync()).Value);
    }

    [GameDataFact]
    public async Task Missing_money_leaves_the_materials_untouched()
    {
        if (!TablesLoaded()) return;

        await SeedStackAsync(5);
        await SeedMoneyAsync(MoneyId.Copper, 10);

        var paid = await PayAsync([(Stackable, 2)], [(MoneyId.Copper, 11)]);

        Assert.False(paid);
        Assert.Equal(5, Assert.Single(await StacksAsync()).Value);
        Assert.Equal(10, await MoneyAsync(MoneyId.Copper));
    }

    [GameDataFact]
    public async Task A_full_payment_takes_materials_and_money_together()
    {
        if (!TablesLoaded()) return;

        await SeedStackAsync(5);
        await SeedMoneyAsync(MoneyId.Copper, 10);

        var paid = await PayAsync([(Stackable, 5), (0, 9)], [(MoneyId.Copper, 10), (MoneyId.Gold, 0)]);

        Assert.True(paid);
        Assert.Empty(await StacksAsync());
        Assert.Equal(0, await MoneyAsync(MoneyId.Copper));
    }

    [GameDataFact]
    public async Task Charging_two_currencies_reports_both_new_balances()
    {
        await SeedMoneyAsync(MoneyId.Copper, 100);
        await SeedMoneyAsync(MoneyId.Gold, 50);
        var changes = new ItemChanges();

        await _client.RunAsync<ItemOpsService>(async (ops, _) =>
        {
            await ops.ChargeAsync(_characterId, changes, costs: [(MoneyId.Copper, 30), (MoneyId.Gold, 20)]);
            await ops.SaveAsync();
        });

        var balances = changes.Used().ToDictionary(used => used.CostType, used => (used.CurrentValue, used.ChangeValue));
        Assert.Equal((70L, -30L), balances[MoneyId.Copper]);
        Assert.Equal((30L, -20L), balances[MoneyId.Gold]);
    }
}
