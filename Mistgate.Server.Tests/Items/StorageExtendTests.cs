using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.ItemStorage;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Warehouse extension through the handler: slots are bought with the INVENTORY_EXTEND currency, never past the maximum,
/// and only an INVENTORY_EXTEND_ITEM ticket of the warehouse adds slots.
/// </summary>
public sealed class StorageExtendTests : IAsyncLifetime
{
    /// <summary>INVENTORY_EXTEND, InventoryType 2: 50 open, 100 max, 5 of cost type 91 a slot.</summary>
    private const int SlotCurrency = 91;

    private const int SlotPrice = 5;
    private const int OpenSlots = 50;
    private const int MaxSlots = 100;

    /// <summary>ITEM 501100011: stackable, no extension ticket.</summary>
    private const int NotATicket = 501100011;

    /// <summary>INVENTORY_EXTEND_ITEM 7: a ticket of the XDRACO storage (InventoryType 3), not of the warehouse.</summary>
    private const int XdracoTicket = 141000001;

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

    private static bool TablesLoaded() =>
        TestServer.Data.Table("INVENTORY_EXTEND").Where("InventoryType", 2).FirstOrDefault()?.Int("ExtendValueType") == SlotCurrency;

    private Task SeedMoneyAsync(long amount)
    {
        return _server.WithDbAsync(db =>
        {
            db.Currencies.Add(new CharacterCurrency { CharacterId = _characterId, CostSubType = SlotCurrency, Amount = amount });

            return db.SaveChangesAsync();
        });
    }

    private Task<long> MoneyAsync()
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == _characterId && currency.CostSubType == SlotCurrency)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    private Task<long> SeedItemAsync(int itemIndex, int count)
    {
        return _server.WithDbAsync(async db =>
        {
            var item = new InventoryItem { CharacterId = _characterId, ItemIndex = itemIndex, StackCount = count };
            db.Items.Add(item);
            await db.SaveChangesAsync();

            return item.Id;
        });
    }

    private Task<int> ItemCountAsync(int itemIndex)
    {
        return _server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == _characterId && item.ItemIndex == itemIndex)
            .SumAsync(item => item.StackCount));
    }

    private async Task<GAME_CLIENT_ITEM_STORAGE_EXTEND> ExtendAsync(uint count, long useItemUid = 0, int useItemCount = 0)
    {
        _client.ClearSent();
        await _client.SendAsync<ItemStorageExtendHandler>(new CLIENT_GAME_ITEM_STORAGE_EXTEND
        {
            ExtendCount = count,
            UseItemUid = (ulong)useItemUid,
            UseItemCount = useItemCount,
        });

        return _client.Received<GAME_CLIENT_ITEM_STORAGE_EXTEND>(PacketType.GameClientItemStorageExtend).Single();
    }

    [GameDataFact]
    public async Task An_oversized_extension_buys_and_charges_only_the_slots_left()
    {
        if (!TablesLoaded()) return;

        await SeedMoneyAsync(10_000_000);

        var reply = await ExtendAsync(1_000_000);

        Assert.Equal(0u, reply.Result);
        Assert.Equal((uint)(MaxSlots - OpenSlots), reply.ExtendCount);
        Assert.Equal((uint)MaxSlots, reply.StorageCount);
        Assert.Equal(10_000_000 - (MaxSlots - OpenSlots) * SlotPrice, await MoneyAsync());
    }

    [GameDataFact]
    public async Task A_huge_extension_count_is_answered_at_once()
    {
        if (!TablesLoaded()) return;

        await SeedMoneyAsync(10_000_000);
        var watch = Stopwatch.StartNew();

        var reply = await ExtendAsync(int.MaxValue);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"took {watch.Elapsed}");
        Assert.Equal((uint)MaxSlots, reply.StorageCount);
    }

    [GameDataFact]
    public async Task A_full_warehouse_is_not_charged()
    {
        if (!TablesLoaded()) return;

        await SeedMoneyAsync(1000);
        await ExtendAsync(MaxSlots);
        var left = await MoneyAsync();

        var reply = await ExtendAsync(1);

        Assert.NotEqual(0u, reply.Result);
        Assert.Equal(left, await MoneyAsync());
    }

    [GameDataTheory]
    [InlineData(NotATicket)]
    [InlineData(XdracoTicket)]
    public async Task An_item_that_is_no_warehouse_ticket_adds_no_slots(int itemIndex)
    {
        if (!TablesLoaded()) return;

        var item = await SeedItemAsync(itemIndex, 5);

        var reply = await ExtendAsync(1, item, 1);

        Assert.NotEqual(0u, reply.Result);
        Assert.Equal((uint)OpenSlots, reply.StorageCount);
        Assert.Equal(5, await ItemCountAsync(itemIndex));
    }
}
