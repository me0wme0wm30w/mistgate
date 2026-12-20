using Mistgate.Game.Achievements;
using Mistgate.Game;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GreatBuilding;

/// <summary>
/// CLIENT_GAME_UPGRADE_BUILDING_REQUEST (60579) -> GAME_CLIENT_UPGRADE_BUILDING_REQUEST. Once the next step's
/// achievement / building conditions hold, pay its needs and start its timer (UpgradeTime minutes). An upgrade found
/// finished here counts its level on the building's level play-data counter.
/// </summary>
[Packet(PacketType.ClientGameUpgradeBuildingRequest)]
public sealed class UpgradeBuildingRequestHandler(GreatBuildingService buildings, PlayDataService playData)
    : PacketHandler<CLIENT_GAME_UPGRADE_BUILDING_REQUEST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_BUILDING_REQUEST req)
    {
        var reply = new GAME_CLIENT_UPGRADE_BUILDING_REQUEST { BuildingUid = req.BuildingUid };
        var buildingId = (int)req.BuildingUid;
        if (ctx.Session.CharacterId is not { } characterId || buildings.Def(buildingId) is not { } definition)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotFoundBuilding;
            await Reply(ctx, reply);
            return;
        }

        var building = await buildings.GetAsync(characterId, buildingId);
        GreatBuildingService.Settle(building);
        await playData.TrackAsync(ctx, characterId, PlayDataEvents.BuildingLevelReached(buildingId), building.Level);
        var nextStep = buildings.Step(buildingId, building.Level + 1);

        if (!building.Opened)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotOpenedBuilding;
        }
        else if (building.UpgradeEndAt > 0)
        {
            reply.Result = (uint)PacketError.GreatBuildingUpgradeAlreadyProgress;
        }
        else if (nextStep is null || building.Level >= definition.Int("BuildingMaxStep"))
        {
            reply.Result = (uint)PacketError.GreatBuildingNotFoundTableData;
        }
        else if (!await buildings.StepConditionsMetAsync(characterId, nextStep))
        {
            reply.Result = (uint)PacketError.GreatBuildingUpgradeConditionNotMet;
        }
        else if (await buildings.PayAsync(characterId, nextStep) is not { } paid)
        {
            reply.Result = (uint)PacketError.GreatBuildingUpgradeConditionNotMet;
        }
        else
        {
            var seconds = Math.Max(1, nextStep.Int("UpgradeTime")) * 60L;
            building.UpgradeEndAt = UnixTime.Now + seconds;
            reply.UpgradeRemainTime = (ulong)seconds;
            reply.CostInfo.AddRange(paid.Costs);
            reply.DelItemList.AddRange(paid.Items);
        }

        await buildings.SaveAsync();
        await Reply(ctx, reply);
    }

    private static Task Reply(PacketContext ctx, GAME_CLIENT_UPGRADE_BUILDING_REQUEST reply) =>
        ctx.SendAsync(PacketType.GameClientUpgradeBuildingRequest, reply);
}
