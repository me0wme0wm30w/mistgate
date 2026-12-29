using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Buildings;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Domain.Unsealing;
using Mistgate.Game;
using Mistgate.Game.Costs;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.GreatBuilding;
using Mistgate.Server.Handlers.World.Unsealing;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Accelerations through their handlers: time is bought only with an ITEM_UNSEALING_ACCELERATION item or its currency,
/// and an item cuts the time its row gives, whatever the request asks for.
/// </summary>
public sealed class AccelerationPaymentTests : IAsyncLifetime
{
    /// <summary>ITEM_UNSEALING_ACCELERATION 60: item 601200501 gives 60 minutes; 60 gold (cost 4) buy 60 minutes.</summary>
    private const int AccelerationItem = 601200501;

    private const int AccelerationMinutes = 60;

    /// <summary>GREAT_BUILDING 1000000.</summary>
    private const int Building = 1000000;

    /// <summary>ITEM 501100011: stackable, no acceleration item.</summary>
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

    private static bool TablesLoaded() =>
        TestServer.Data.Table("ITEM_UNSEALING_ACCELERATION").Find("ItemId", AccelerationItem) is not null;

    private Task SeedAsync<T>(T row) where T : class
    {
        return _server.WithDbAsync(db =>
        {
            db.Set<T>().Add(row);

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

    private async Task<int> AccelerateSlotAsync(int costType, int value)
    {
        _client.ClearSent();
        await _client.SendAsync<UnsealingAcceleratePointHandler>(new CLIENT_WORLD_UNSEALING_ACCELERATE_POINT
        {
            UnsealingSlot = 1,
            UnsealingPointType = costType,
            UnsealingPointValue = value,
        });

        return _client.Received<GAME_CLIENT_UNSEALING_ACCELERATE_POINT>(PacketType.GameClientUnsealingAcceleratePoint)
            .Single().Result;
    }

    private async Task<long> AccelerateBuildingAsync(int itemIndex, uint minutes)
    {
        var endsAt = UnixTime.Now + 10 * 3600;
        await SeedAsync(new GreatBuilding { CharacterId = _characterId, BuildingUid = Building, Opened = true, UpgradeEndAt = endsAt });
        await SeedAsync(new InventoryItem { CharacterId = _characterId, ItemIndex = itemIndex, StackCount = 5 });

        await _client.SendAsync<UpgradeAccelerationHandler>(new CLIENT_GAME_UPGRADE_ACCELERATION
        {
            BuildingUid = Building,
            UseItemId = (uint)itemIndex,
            PointValue = minutes,
        });

        var building = await _server.WithDbAsync(db => db.Set<GreatBuilding>().SingleAsync(row => row.CharacterId == _characterId));

        return endsAt - building.UpgradeEndAt;
    }

    [GameDataFact]
    public async Task An_unsealing_slot_is_not_accelerated_with_another_currency()
    {
        if (!TablesLoaded()) return;

        await SeedAsync(new UnsealingSlot { CharacterId = _characterId, Slot = 1, StartTime = UnixTime.Now, Duration = 36000 });
        await SeedAsync(new CharacterCurrency { CharacterId = _characterId, CostSubType = MoneyId.Copper, Amount = 1000 });

        Assert.NotEqual(0, await AccelerateSlotAsync(MoneyId.Copper, 600));
        Assert.Equal(1000, await MoneyAsync(MoneyId.Copper));
    }

    [GameDataFact]
    public async Task An_unsealing_slot_is_accelerated_with_its_own_currency()
    {
        if (!TablesLoaded()) return;

        await SeedAsync(new UnsealingSlot { CharacterId = _characterId, Slot = 1, StartTime = UnixTime.Now, Duration = 36000 });
        await SeedAsync(new CharacterCurrency { CharacterId = _characterId, CostSubType = MoneyId.Gold, Amount = 1000 });

        Assert.Equal(0, await AccelerateSlotAsync(MoneyId.Gold, 60));
        Assert.Equal(940, await MoneyAsync(MoneyId.Gold));
    }

    [GameDataFact]
    public async Task A_building_upgrade_is_not_accelerated_with_an_item_that_is_no_acceleration_item()
    {
        if (!TablesLoaded()) return;

        Assert.Equal(0, await AccelerateBuildingAsync(Junk, 100_000));
    }

    [GameDataFact]
    public async Task An_acceleration_item_cuts_its_own_time_whatever_the_request_asks()
    {
        if (!TablesLoaded()) return;

        Assert.Equal(AccelerationMinutes * 60, await AccelerateBuildingAsync(AccelerationItem, 100_000));
    }
}
