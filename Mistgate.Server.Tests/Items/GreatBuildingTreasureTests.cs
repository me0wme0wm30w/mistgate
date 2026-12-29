using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Game.Costs;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.GreatBuilding;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Treasure upgrades through the handler: the ITEM_MAKE recipe named by the request decides what is taken (the treasure,
/// its materials and its cost); extra items in the request are refused, never taken.
/// </summary>
public sealed class GreatBuildingTreasureTests : IAsyncLifetime
{
    /// <summary>ITEM_MAKE 954660: treasure 270100001 and 1000 copper -> 2 x 1409200002.</summary>
    private const int Recipe = 954660;

    private const int Treasure = 270100001;
    private const int Reward = 1409200002;
    private const int Price = 1000;

    /// <summary>ITEM 501100011: stackable, in no treasure recipe.</summary>
    private const int Junk = 501100011;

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

    private static bool TablesLoaded() => TestServer.Data.Table("ITEM_MAKE").Find("ItemMakeId", Recipe) is not null;

    private Task<long> SeedAsync(int itemIndex, int count)
    {
        return _server.WithDbAsync(async db =>
        {
            var item = new InventoryItem { CharacterId = _characterId, ItemIndex = itemIndex, StackCount = count };
            db.Items.Add(item);
            await db.SaveChangesAsync();

            return item.Id;
        });
    }

    private Task SeedCopperAsync(long amount)
    {
        return _server.WithDbAsync(db =>
        {
            db.Currencies.Add(new CharacterCurrency { CharacterId = _characterId, CostSubType = MoneyId.Copper, Amount = amount });

            return db.SaveChangesAsync();
        });
    }

    private Task<long> CopperAsync()
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(row => row.CharacterId == _characterId && row.CostSubType == MoneyId.Copper)
            .Select(row => row.Amount)
            .SingleAsync());
    }

    private Task<int> CountAsync(int itemIndex)
    {
        return _server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == _characterId && item.ItemIndex == itemIndex)
            .SumAsync(item => item.StackCount));
    }

    private async Task<int> UpgradeAsync(long treasureUid, params _use_item[] uses)
    {
        var request = new CLIENT_GAME_UPGRADE_GREAT_BUILDING_TREASURE { ItemMakeId = Recipe, UpgradeItemUid = (ulong)treasureUid };
        request.UseItemList.AddRange(uses);
        _client.ClearSent();
        await _client.SendAsync<UpgradeGreatBuildingTreasureHandler>(request);

        return _client.Received<GAME_CLIENT_UPGRADE_GREAT_BUILDING_TREASURE>(
            PacketType.GameClientUpgradeGreatBuildingTreasure).Single().Result;
    }

    [GameDataFact]
    public async Task An_upgrade_takes_the_treasure_and_the_recipe_cost()
    {
        if (!TablesLoaded()) return;

        var treasure = await SeedAsync(Treasure, 3);
        await SeedCopperAsync(5000);

        Assert.Equal(0, await UpgradeAsync(treasure));

        Assert.Equal(2, await CountAsync(Treasure));
        Assert.Equal(2, await CountAsync(Reward));
        Assert.Equal(5000 - Price, await CopperAsync());
    }

    [GameDataFact]
    public async Task An_upgrade_without_the_recipe_cost_is_refused()
    {
        if (!TablesLoaded()) return;

        var treasure = await SeedAsync(Treasure, 3);
        await SeedCopperAsync(Price - 1);

        Assert.NotEqual(0, await UpgradeAsync(treasure));
        Assert.Equal(3, await CountAsync(Treasure));
        Assert.Equal(0, await CountAsync(Reward));
    }

    [GameDataTheory]
    [InlineData(-5)]
    [InlineData(0)]
    public async Task A_material_with_a_count_below_one_is_refused(int count)
    {
        if (!TablesLoaded()) return;

        var treasure = await SeedAsync(Treasure, 3);
        var junk = await SeedAsync(Junk, 10);
        await SeedCopperAsync(5000);

        Assert.NotEqual(0, await UpgradeAsync(treasure, new _use_item { ItemUid = (ulong)junk, Count = count }));
        Assert.Equal(10, await CountAsync(Junk));
        Assert.Equal(0, await CountAsync(Reward));
    }

    [GameDataFact]
    public async Task A_material_outside_the_recipe_is_refused_and_kept()
    {
        if (!TablesLoaded()) return;

        var treasure = await SeedAsync(Treasure, 3);
        var junk = await SeedAsync(Junk, 10);
        await SeedCopperAsync(5000);

        Assert.NotEqual(0, await UpgradeAsync(treasure, new _use_item { ItemUid = (ulong)junk, Count = 4 }));
        Assert.Equal(10, await CountAsync(Junk));
        Assert.Equal(3, await CountAsync(Treasure));
        Assert.Equal(0, await CountAsync(Reward));
    }
}
