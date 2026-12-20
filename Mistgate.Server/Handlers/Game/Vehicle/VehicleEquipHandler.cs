using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Vehicle;

/// <summary>
/// CLIENT_GAME_VEHICLE_EQUIP {vehicle_group}: choose the active vehicle group (must be unlocked). No reply.
/// </summary>
[Packet(PacketType.ClientGameVehicleEquip)]
public sealed class VehicleEquipHandler(GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_VEHICLE_EQUIP>
{
    /// <summary>VehicleRide key whose Level holds the equipped vehicle group.</summary>
    private const int EquippedGroupKey = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_VEHICLE_EQUIP req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;

        var vehicle = await growth.FindAsync(characterId, GrowthKind.Vehicle, req.VehicleGroup);
        if (vehicle?.Grade is not > 0) return;

        var equipped = await growth.GetAsync(characterId, GrowthKind.VehicleRide, EquippedGroupKey);
        equipped.Level = req.VehicleGroup;
        await growth.SaveAsync();

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
