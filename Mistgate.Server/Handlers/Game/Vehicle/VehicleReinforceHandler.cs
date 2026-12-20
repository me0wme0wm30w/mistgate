using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Game.Vehicles;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Vehicle;

/// <summary>
/// CLIENT_GAME_VEHICLE_REINFORCE {vehicle_group, reinforce_count}: feed vehicle exp. No reply; changes are pushed.
/// </summary>
[Packet(PacketType.ClientGameVehicleReinforce)]
public sealed class VehicleReinforceHandler(VehicleService vehicles, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_VEHICLE_REINFORCE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_VEHICLE_REINFORCE req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var result = await vehicles.ReinforceAsync(characterId, req.VehicleGroup, req.ReinforceCount, changes);
        if (result != ItemOpsService.Ok) return;

        await vehicles.SaveAsync();
        await ItemOpsService.PushAsync(ctx, changes);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
