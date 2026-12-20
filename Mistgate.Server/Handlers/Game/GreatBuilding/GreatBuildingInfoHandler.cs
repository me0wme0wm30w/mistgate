using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GreatBuilding;

/// <summary>
/// CLIENT_GAME_GREAT_BUILDING_INFO (60577) -> GAME_CLIENT_GREAT_BUILDING_INFO. Every great building with the caller's
/// progress.
/// </summary>
[Packet(PacketType.ClientGameGreatBuildingInfo)]
public sealed class GreatBuildingInfoHandler(GreatBuildingService buildings)
    : PacketHandler<CLIENT_GAME_GREAT_BUILDING_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GREAT_BUILDING_INFO req)
    {
        var reply = new GAME_CLIENT_GREAT_BUILDING_INFO();
        if (ctx.Session.CharacterId is { } characterId)
        {
            var owned = await buildings.ListAsync(characterId);

            // Count (not Any) so every building with a finished upgrade gets settled.
            if (owned.Count(GreatBuildingService.Settle) > 0)
            {
                await buildings.SaveAsync();
            }

            foreach (var row in buildings.Rows)
            {
                var buildingId = row.Int("GreatBuildingId");
                var progress = owned.FirstOrDefault(building => building.BuildingUid == buildingId);
                reply.GreatBuildingInfo.Add(buildings.View(progress, buildingId));
            }
        }

        await ctx.SendAsync(PacketType.GameClientGreatBuildingInfo, reply);
    }
}
