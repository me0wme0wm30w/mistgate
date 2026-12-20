using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Game.Vehicles;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Vehicle;

/// <summary>
/// CLIENT_GAME_VEHICLE_ITEM_EQUIP {vehicle_group_id, position, item_uid}: put an item into a vehicle slot (up to
/// VEHICLE.EquipItemSlotCount of the current grade; uid 0 empties the slot). No reply.
/// </summary>
[Packet(PacketType.ClientGameVehicleItemEquip)]
public sealed class VehicleItemEquipHandler(
    VehicleService vehicles,
    GrowthService growth,
    ItemOpsService itemOps,
    CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_VEHICLE_ITEM_EQUIP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_VEHICLE_ITEM_EQUIP req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;

        var vehicle = await growth.FindAsync(characterId, GrowthKind.Vehicle, req.VehicleGroupId);
        var row = vehicle is null ? null : vehicles.Row(req.VehicleGroupId, vehicle.Grade);
        if (row is null || req.Position < 1 || req.Position > row.Int("EquipItemSlotCount")) return;

        var emptiesSlot = req.ItemUID == 0;
        if (!emptiesSlot && await itemOps.FindAsync(characterId, req.ItemUID) is null) return;

        await growth.BindAsync(characterId, BindingKind.VehicleItem, req.VehicleGroupId, req.Position, (long)req.ItemUID);
        await growth.SaveAsync();

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
