using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Game.Vehicles;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Vehicle;

/// <summary>
/// CLIENT_GAME_VEHICLE_RIDE_EQUIP {vehicle_index}: choose the mount to ride (must be owned) ->
/// GAME_CLIENT_VEHICLE_RIDE_EQUIP.
/// </summary>
[Packet(PacketType.ClientGameVehicleRideEquip)]
public sealed class VehicleRideEquipHandler(VehicleService vehicles, GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_VEHICLE_RIDE_EQUIP>
{
    /// <summary>VehicleRide key whose Level holds the equipped ride vehicle index.</summary>
    private const int RideKey = 0;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_VEHICLE_RIDE_EQUIP req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;

        var ownsRide = await vehicles.OwnsRideAsync(characterId, req.VehicleIndex);
        var result = ownsRide ? ItemOpsService.Ok : ItemOpsService.ErrState;

        if (result == ItemOpsService.Ok)
        {
            var ride = await growth.GetAsync(characterId, GrowthKind.VehicleRide, RideKey);
            ride.Level = req.VehicleIndex;
            await growth.SaveAsync();
        }

        var reply = new GAME_CLIENT_VEHICLE_RIDE_EQUIP { Result = result, VehicleIndex = req.VehicleIndex };
        await ctx.SendAsync(PacketType.GameClientVehicleRideEquip, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
