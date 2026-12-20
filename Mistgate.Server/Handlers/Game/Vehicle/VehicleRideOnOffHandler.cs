using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Vehicle;

/// <summary>
/// CLIENT_GAME_VEHICLE_RIDE_ON_OFF {loc, is_ride}: mount / dismount the equipped vehicle ->
/// GAME_CLIENT_VEHICLE_RIDE_ON_OFF.
/// </summary>
[Packet(PacketType.ClientGameVehicleRideOnOff)]
public sealed class VehicleRideOnOffHandler(GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_VEHICLE_RIDE_ON_OFF>
{
    /// <summary>VehicleRide key: Level = equipped ride vehicle index, Grade = 1 while riding.</summary>
    private const int RideKey = 0;
    private const int Riding = 1;
    private const int NotRiding = 0;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_VEHICLE_RIDE_ON_OFF req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var ride = await growth.GetAsync(characterId, GrowthKind.VehicleRide, RideKey);

        var noRideEquipped = ride.Level == 0;
        var result = req.IsRide && noRideEquipped ? ItemOpsService.ErrState : ItemOpsService.Ok;

        if (result == ItemOpsService.Ok)
        {
            ride.Grade = req.IsRide ? Riding : NotRiding;
            await growth.SaveAsync();
        }

        var reply = new GAME_CLIENT_VEHICLE_RIDE_ON_OFF
        {
            Uid = (ulong)characterId,
            VehicleIndex = req.IsRide ? ride.Level : 0,
            Loc = req.Loc,
            Result = result,
        };
        await ctx.SendAsync(PacketType.GameClientVehicleRideOnOff, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
