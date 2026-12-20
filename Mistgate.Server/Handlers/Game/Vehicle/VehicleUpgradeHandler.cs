using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Game.Vehicles;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Vehicle;

/// <summary>
/// CLIENT_GAME_VEHICLE_UPGRADE {vehicle_group}: grade up a max-level vehicle. No reply; changes are pushed.
/// </summary>
[Packet(PacketType.ClientGameVehicleUpgrade)]
public sealed class VehicleUpgradeHandler(VehicleService vehicles, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_VEHICLE_UPGRADE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_VEHICLE_UPGRADE req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var result = await vehicles.UpgradeAsync(characterId, req.VehicleGroup, changes);
        if (result != ItemOpsService.Ok) return;

        await vehicles.SaveAsync();
        await ItemOpsService.PushAsync(ctx, changes);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
