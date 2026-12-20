using Mistgate.Game.Achievements;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GreatBuilding;

/// <summary>
/// CLIENT_GAME_UPGRADE_BUILDING_REQUEST_COMPLETE (60580) -> GAME_CLIENT_UPGRADE_BUILDING_REQUEST_COMPLETE. Finish an
/// upgrade whose timer has ended. The level reached counts on the building's level play-data counter.
/// </summary>
[Packet(PacketType.ClientGameUpgradeBuildingRequestComplete)]
public sealed class UpgradeBuildingRequestCompleteHandler(GreatBuildingService buildings, PlayDataService playData)
    : PacketHandler<CLIENT_GAME_UPGRADE_BUILDING_REQUEST_COMPLETE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_BUILDING_REQUEST_COMPLETE req)
    {
        var reply = new GAME_CLIENT_UPGRADE_BUILDING_REQUEST_COMPLETE { BuildingUid = req.BuildingUid };
        var buildingId = (int)req.BuildingUid;

        if (ctx.Session.CharacterId is not { } characterId || buildings.Def(buildingId) is null)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotFoundBuilding;
        }
        else
        {
            var building = await buildings.GetAsync(characterId, buildingId);
            if (building.UpgradeEndAt == 0)
            {
                reply.Result = (uint)PacketError.GreatBuildingUpgradeNotInProgress;
            }
            else if (!GreatBuildingService.Settle(building))
            {
                reply.Result = (uint)PacketError.GreatBuildingUpgradeAlreadyProgress;
            }

            await buildings.SaveAsync();
            await playData.RecordAsync(ctx, characterId, PlayDataEvents.BuildingLevelReached(buildingId), building.Level);
            reply.ResultLevel = (uint)building.Level;
        }

        await ctx.SendAsync(PacketType.GameClientUpgradeBuildingRequestComplete, reply);
    }
}
