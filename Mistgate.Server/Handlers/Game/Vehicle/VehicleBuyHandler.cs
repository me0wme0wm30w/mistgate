using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Game.Vehicles;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Vehicle;

/// <summary>CLIENT_GAME_VEHICLE_BUY {vehicle_index}: buy a VEHICLE_RIDE mount -> GAME_CLIENT_VEHICLE_BUY.</summary>
[Packet(PacketType.ClientGameVehicleBuy)]
public sealed class VehicleBuyHandler(VehicleService vehicles, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_VEHICLE_BUY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_VEHICLE_BUY req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var result = await vehicles.BuyAsync(characterId, req.VehicleIndex, changes);
        if (result == ItemOpsService.Ok)
        {
            await vehicles.SaveAsync();
        }

        var reply = new GAME_CLIENT_VEHICLE_BUY { Result = result, VehicleIndex = req.VehicleIndex };
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(changes.Stacks);
        await ctx.SendAsync(PacketType.GameClientVehicleBuy, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
