using Mistgate.Game;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GreatBuilding;

/// <summary>
/// CLIENT_GAME_HARVEST_PRODUCTS_FROM_BUILDING (60582) -> GAME_CLIENT_HARVEST_PRODUCTS_FROM_BUILDING. Collect the
/// current step's product (ManufactureType 1 = cost / 2 = item of ManufactureKind, ManufactureNum each) once per hour.
/// </summary>
[Packet(PacketType.ClientGameHarvestProductsFromBuilding)]
public sealed class HarvestProductsFromBuildingHandler(GreatBuildingService buildings, InventoryService inventory)
    : PacketHandler<CLIENT_GAME_HARVEST_PRODUCTS_FROM_BUILDING>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HARVEST_PRODUCTS_FROM_BUILDING req)
    {
        var reply = new GAME_CLIENT_HARVEST_PRODUCTS_FROM_BUILDING { BuildingId = req.BuildingId };
        var buildingId = (int)req.BuildingId;
        if (ctx.Session.CharacterId is not { } characterId || buildings.Def(buildingId) is null)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotFoundBuilding;
            await Reply(ctx, reply);
            return;
        }

        var building = await buildings.GetAsync(characterId, buildingId);
        var step = buildings.Step(buildingId, building.Level);
        var now = UnixTime.Now;

        if (!building.Opened)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotOpenedBuilding;
        }
        else if (!HasProduct(step) || now - building.LastHarvestTime < GreatBuildingService.HarvestIntervalSeconds)
        {
            reply.Result = (uint)PacketError.GreatBuildingCanNotHarvest;
        }
        else
        {
            var productType = step!.Int("ManufactureType");
            var productKind = step.Int("ManufactureKind");
            var productCount = step.Int("ManufactureNum");

            if (productType == GreatBuildingService.NeedTypeCost)
            {
                reply.UpdateCostInfo.Add((await inventory.AddCurrencyAsync(characterId, productKind, productCount))!);
            }
            else
            {
                var item = await inventory.AddItemAsync(characterId, productKind, productCount);
                await inventory.SaveAsync();
                reply.UpdateItem.Add(InventoryService.View(item));
            }

            building.LastHarvestTime = now;
            reply.GainType = (uint)productType;
            reply.RewardId = (uint)productKind;
            reply.RewardCount = (uint)productCount;
            reply.LastHarvestTime = (ulong)now;
            await buildings.SaveAsync();
        }

        await Reply(ctx, reply);
    }

    private static bool HasProduct(CsvRow? step) =>
        step is not null && step.Int("ManufactureNum") > 0 && step.Int("ManufactureKind") > 0;

    private static Task Reply(PacketContext ctx, GAME_CLIENT_HARVEST_PRODUCTS_FROM_BUILDING reply) =>
        ctx.SendAsync(PacketType.GameClientHarvestProductsFromBuilding, reply);
}
