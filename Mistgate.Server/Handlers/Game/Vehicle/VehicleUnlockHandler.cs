using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Game.Vehicles;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Vehicle;

/// <summary>
/// CLIENT_GAME_VEHICLE_UNLOCK {vehicle_group}: unlock grade 1 of a VEHICLE group. No reply; changes are pushed.
/// </summary>
[Packet(PacketType.ClientGameVehicleUnlock)]
public sealed class VehicleUnlockHandler(VehicleService vehicles, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_VEHICLE_UNLOCK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_VEHICLE_UNLOCK req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var result = await vehicles.UnlockAsync(characterId, req.VehicleGroup, changes);
        if (result != ItemOpsService.Ok) return;

        await vehicles.SaveAsync();
        await ItemOpsService.PushAsync(ctx, changes);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
