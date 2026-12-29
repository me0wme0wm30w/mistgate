using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Game.Costs;
using Mistgate.Game.Items;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>Item stacking and all-or-nothing consumption (ItemOpsService) on real ITEM rows.</summary>
public sealed class ItemOpsServiceTests : IAsyncLifetime
{
    /// <summary>ITEM 501100011: Stackable 99999 (UseId 501000011).</summary>
    private const int Stackable = 501100011;

    /// <summary>ITEM 200101000: Stackable 0 (equipment).</summary>
    private const int Equipment = 200101000;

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

    private Task<long> SeedAsync(int itemIndex, int count, bool locked = false)
    {
        return _server.WithDbAsync(async db =>
        {
            var item = new InventoryItem
            {
                CharacterId = _characterId,
                ItemIndex = itemIndex,
                StackCount = count,
                IsLocked = locked,
            };

            db.Items.Add(item);
            await db.SaveChangesAsync();

            return item.Id;
        });
    }

    private Task SeedCopperAsync(long amount)
    {
        return _server.WithDbAsync(db =>
        {
            var copper = new CharacterCurrency
            {
                CharacterId = _characterId,
                CostSubType = MoneyId.Copper,
                Amount = amount,
            };
            db.Currencies.Add(copper);

            return db.SaveChangesAsync();
        });
    }

    private Task<List<InventoryItem>> ItemsAsync()
    {
        return _server.WithDbAsync(db => db.Items
            .AsNoTracking()
            .Where(item => item.CharacterId == _characterId)
            .OrderBy(item => item.Id)
            .ToListAsync());
    }

    private Task<long> CurrencyAmountAsync()
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == _characterId)
            .Select(currency => currency.Amount)
            .SingleAsync());
    }

    private async Task<int> ChargeAsync(
        IEnumerable<(int Id, long Count)>? materials = null,
        IEnumerable<(int Type, long Amount)>? costs = null)
    {
        var result = -1;

        await _client.RunAsync<ItemOpsService>(async (ops, _) =>
        {
            result = await ops.ChargeAsync(_characterId, new ItemChanges(), materials, costs);
            await ops.SaveAsync();
        });

        return result;
    }

    [GameDataFact]
    public async Task Stackable_items_granted_in_one_operation_merge_into_one_stack()
    {
        await _client.RunAsync<ItemOpsService>(async (itemOps, _) =>
        {
            var changes = new ItemChanges();
            await itemOps.GiveItemAsync(_characterId, Stackable, 3, changes);
            await itemOps.GiveItemAsync(_characterId, Stackable, 4, changes);
            await itemOps.SaveAsync();

            Assert.Single(changes.Granted);
        });

        var stack = Assert.Single(await ItemsAsync());
        Assert.Equal(7, stack.StackCount);
    }

    [GameDataFact]
    public async Task Stackable_items_merge_into_the_stack_already_owned()
    {
        await SeedAsync(Stackable, 5);

        await _client.RunAsync<ItemOpsService>(async (ops, _) =>
        {
            await ops.GiveItemAsync(_characterId, Stackable, 2, new ItemChanges());
            await ops.SaveAsync();
        });

        var stack = Assert.Single(await ItemsAsync());
        Assert.Equal(7, stack.StackCount);
    }

    [GameDataFact]
    public async Task Non_stackable_items_become_one_row_per_unit()
    {
        await _client.RunAsync<ItemOpsService>(async (ops, _) =>
        {
            await ops.GiveItemAsync(_characterId, Equipment, 3, new ItemChanges());
            await ops.SaveAsync();
        });

        var items = await ItemsAsync();
        Assert.Equal(3, items.Count);
        Assert.All(items, item => Assert.Equal(1, item.StackCount));
    }

    [GameDataFact]
    public async Task Unknown_items_are_not_granted()
    {
        await _client.RunAsync<ItemOpsService>(async (itemOps, _) =>
        {
            var granted = await itemOps.GiveItemAsync(_characterId, 999999999, 1, new ItemChanges());
            await itemOps.SaveAsync();

            Assert.Null(granted);
        });

        Assert.Empty(await ItemsAsync());
    }

    [GameDataFact]
    public async Task Consumption_spans_stacks_and_deletes_the_emptied_one()
    {
        var first = await SeedAsync(Stackable, 2);
        var second = await SeedAsync(Stackable, 5);

        var result = await ChargeAsync(materials: [(Stackable, 4)]);

        Assert.Equal(ItemOpsService.Ok, result);
        var left = Assert.Single(await ItemsAsync());

        // The oldest stack is used first.
        Assert.Equal(second, left.Id);
        Assert.Equal(3, left.StackCount);
        Assert.DoesNotContain(await ItemsAsync(), item => item.Id == first);
    }

    [GameDataFact]
    public async Task Not_enough_material_takes_nothing()
    {
        await SeedAsync(Stackable, 2);

        var result = await ChargeAsync(materials: [(Stackable, 3)]);

        Assert.Equal(ItemOpsService.ErrMaterial, result);
        Assert.Equal(2, Assert.Single(await ItemsAsync()).StackCount);
    }

    [GameDataFact]
    public async Task Locked_stacks_are_never_consumed()
    {
        await SeedAsync(Stackable, 10, locked: true);

        var result = await ChargeAsync(materials: [(Stackable, 1)]);

        Assert.Equal(ItemOpsService.ErrMaterial, result);
        Assert.Equal(10, Assert.Single(await ItemsAsync()).StackCount);
    }

    [GameDataFact]
    public async Task Not_enough_currency_takes_neither_currency_nor_materials()
    {
        await SeedAsync(Stackable, 5);
        await SeedCopperAsync(100);

        var result = await ChargeAsync(materials: [(Stackable, 1)], costs: [(MoneyId.Copper, 101)]);

        Assert.Equal(ItemOpsService.ErrCost, result);
        Assert.Equal(5, Assert.Single(await ItemsAsync()).StackCount);
        Assert.Equal(100, await CurrencyAmountAsync());
    }

    [GameDataFact]
    public async Task Materials_and_currency_are_taken_together_when_everything_is_there()
    {
        await SeedAsync(Stackable, 5);
        await SeedCopperAsync(100);

        var result = await ChargeAsync(materials: [(Stackable, 5)], costs: [(MoneyId.Copper, 60)]);

        Assert.Equal(ItemOpsService.Ok, result);
        Assert.Empty(await ItemsAsync());
        Assert.Equal(40, await CurrencyAmountAsync());
    }
}
