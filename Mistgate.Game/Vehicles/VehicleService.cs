using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.GameData;

namespace Mistgate.Game.Vehicles;

/// <summary>
/// Vehicles. VEHICLE groups grow (unlock, level up with exp feeds, grade up) and are tracked as
/// <see cref="GrowthKind.Vehicle"/>; VEHICLE_RIDE mounts are bought (<see cref="GrowthKind.VehicleOwned"/>).
/// </summary>
public sealed class VehicleService(ItemOpsService itemOps, GrowthService growth)
{
    private const int MaxFeedsPerRequest = 1000;
    private const int UpgradeMaterialSlots = 2;
    private const int UnlockCostTypeItem = 2;

    public CsvRow? Row(int group, int grade)
    {
        return itemOps.Table("VEHICLE").Rows
            .FirstOrDefault(row => row.Int("VehicleGroupId") == group && row.Int("Grade") == grade);
    }

    public async Task<int> UnlockAsync(long characterId, int group, ItemChanges changes)
    {
        var row = Row(group, 1);
        if (row is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var vehicle = await growth.GetAsync(characterId, GrowthKind.Vehicle, group);
        if (vehicle.Grade > 0)
        {
            return ItemOpsService.ErrState;
        }

        var unlockItem = (row.Int("UnlockNeedItemId"), row.Long("UnlockNeedItemCount"));
        var result = await itemOps.ChargeAsync(characterId, changes, [unlockItem]);

        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        vehicle.Grade = 1;
        vehicle.Level = 1;

        return ItemOpsService.Ok;
    }

    /// <summary>Feed exp <paramref name="count"/> times (each feed pays the row's item and cost and gives its exp).</summary>
    public async Task<int> ReinforceAsync(long characterId, int group, int count, ItemChanges changes)
    {
        var vehicle = await growth.FindAsync(characterId, GrowthKind.Vehicle, group);
        var row = vehicle is null ? null : Row(group, vehicle.Grade);

        if (vehicle is null || vehicle.Grade == 0 || row is null)
        {
            return ItemOpsService.ErrState;
        }

        var maxLevel = Math.Max(1, row.Int("MaxLv"));
        if (vehicle.Level >= maxLevel)
        {
            return ItemOpsService.ErrMax;
        }

        count = Math.Clamp(count, 1, MaxFeedsPerRequest);

        var feedItem = (row.Int("GetExpNeedItemId"), row.Long("GetExpNeedItemCount") * count);
        var feedCost = (row.Int("GetExpNeedCostId"), row.Long("GetExpNeedCostValue") * count);
        var result = await itemOps.ChargeAsync(characterId, changes, [feedItem], [feedCost]);

        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        vehicle.Exp += Math.Max(1, row.Long("GetExpValue")) * count;

        var expPerLevel = Math.Max(1, row.Long("MaxExp"));
        while (vehicle.Exp >= expPerLevel && vehicle.Level < maxLevel)
        {
            vehicle.Exp -= expPerLevel;
            vehicle.Level++;
        }

        if (vehicle.Level >= maxLevel)
        {
            vehicle.Exp = 0;
        }

        return ItemOpsService.Ok;
    }

    /// <summary>Grade up a max-level vehicle to the next VEHICLE row of its group.</summary>
    public async Task<int> UpgradeAsync(long characterId, int group, ItemChanges changes)
    {
        var vehicle = await growth.FindAsync(characterId, GrowthKind.Vehicle, group);
        var row = vehicle is null ? null : Row(group, vehicle.Grade);

        if (vehicle is null || vehicle.Grade == 0 || row is null)
        {
            return ItemOpsService.ErrState;
        }

        if (Row(group, vehicle.Grade + 1) is null)
        {
            return ItemOpsService.ErrMax;
        }

        if (vehicle.Level < Math.Max(1, row.Int("MaxLv")))
        {
            return ItemOpsService.ErrState;
        }

        var materials = ItemOpsService.Pairs(
            row,
            "UpgradeNeedItem{0:00}Id",
            "UpgradeNeedItem{0:00}Count",
            UpgradeMaterialSlots);
        var cost = ItemOpsService.Cost(row, "UpgradeNeedCostId", "UpgradeNeedCostValue");
        var result = await itemOps.ChargeAsync(characterId, changes, materials, cost);

        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        vehicle.Grade++;
        vehicle.Level = 1;
        vehicle.Exp = 0;

        return ItemOpsService.Ok;
    }

    /// <summary>Buy a VEHICLE_RIDE mount (paid with a currency or, for unlock cost type 2, an item).</summary>
    public async Task<int> BuyAsync(long characterId, int vehicleIndex, ItemChanges changes)
    {
        var row = itemOps.Table("VEHICLE_RIDE").Find("VehicleId", vehicleIndex);
        if (row is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var owned = await growth.GetAsync(characterId, GrowthKind.VehicleOwned, vehicleIndex);
        if (owned.Level > 0)
        {
            return ItemOpsService.ErrState;
        }

        var price = (row.Int("UnlockNeedCostId"), row.Long("UnlockNeedCostValue"));
        var result = row.Int("UnlockNeedCostType") == UnlockCostTypeItem
            ? await itemOps.ChargeAsync(characterId, changes, [price])
            : await itemOps.ChargeAsync(characterId, changes, costs: [price]);

        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        owned.Level = 1;

        return ItemOpsService.Ok;
    }

    /// <summary>A mount is usable when bought or free (no unlock cost).</summary>
    public async Task<bool> OwnsRideAsync(long characterId, int vehicleIndex)
    {
        var row = itemOps.Table("VEHICLE_RIDE").Find("VehicleId", vehicleIndex);
        if (row is null)
        {
            return itemOps.Table("VEHICLE").Find("VehicleId", vehicleIndex) is not null;
        }

        if (row.Long("UnlockNeedCostValue") == 0)
        {
            return true;
        }

        var owned = await growth.FindAsync(characterId, GrowthKind.VehicleOwned, vehicleIndex);
        if (owned?.Level > 0)
        {
            return true;
        }

        // Vehicle groups unlocked by growth ride as the vehicle id of the grade they reached.
        var grownVehicles = await growth.ListAsync(characterId, GrowthKind.Vehicle);

        return grownVehicles.Any(vehicle =>
            vehicle.Grade > 0 && Row((int)vehicle.Key, vehicle.Grade)?.Int("VehicleId") == vehicleIndex);
    }

    public Task SaveAsync() => itemOps.SaveAsync();
}
