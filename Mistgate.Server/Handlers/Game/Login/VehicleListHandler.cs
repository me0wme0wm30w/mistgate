using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Vehicles;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_VEHICLE_LIST -> usable vehicle indexes and the selected mount (GrowthKind.VehicleRide key 0, written by
/// VEHICLE_RIDE_EQUIP). Usable = the VEHICLE row of every unlocked group at its current grade (GrowthKind.Vehicle,
/// key = group, Grade &gt; 0, written by VehicleService.UnlockAsync/UpgradeAsync) plus bought VEHICLE_RIDE mounts
/// (GrowthKind.VehicleOwned, key = VehicleId, Level &gt; 0).
/// </summary>
[Packet(PacketType.ClientGameVehicleList)]
public sealed class VehicleListHandler(GrowthService growth, VehicleService vehicles)
    : PacketHandler<CLIENT_GAME_VEHICLE_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_VEHICLE_LIST req)
    {
        var reply = new GAME_CLIENT_VEHICLE_LIST();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var vehicleIds = new SortedSet<int>();

            foreach (var group in await growth.ListAsync(characterId, GrowthKind.Vehicle))
            {
                if (group.Grade > 0 && vehicles.Row((int)group.Key, group.Grade) is { } row)
                {
                    vehicleIds.Add(row.Int("VehicleId"));
                }
            }

            foreach (var owned in await growth.ListAsync(characterId, GrowthKind.VehicleOwned))
            {
                if (owned.Level > 0)
                {
                    vehicleIds.Add((int)owned.Key);
                }
            }

            reply.VehicleIndexList.AddRange(vehicleIds);

            var ride = await growth.FindAsync(characterId, GrowthKind.VehicleRide, 0);
            reply.EquipVehicleIndex = ride?.Level ?? 0;
        }

        await ctx.SendAsync(PacketType.GameClientVehicleList, reply);
    }
}
