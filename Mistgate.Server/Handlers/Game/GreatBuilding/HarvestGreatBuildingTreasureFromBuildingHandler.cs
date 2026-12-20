using System.Globalization;
using Mistgate.Game;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using BuildingProgress = Mistgate.Domain.Buildings.GreatBuilding;

namespace Mistgate.Server.Handlers.Game.GreatBuilding;

/// <summary>
/// CLIENT_GAME_HARVEST_GREAT_BUILDING_TREASURE_FROM_BUILDING (60795)
/// -> GAME_CLIENT_HARVEST_GREAT_BUILDING_TREASURE_FROM_BUILDING (55017)
/// + GAME_CLIENT_GREAT_BUILDING_TREASURE_NOTIFICATION (55016 {building_id, harvest_item_index, harvest_item_count}).
/// Collects the treasures a building has gathered (GreatBuilding.TreasureCount) as its treasure group's base item
/// (GREAT_BUILDING.TreasureGroupId -> first GREAT_BUILDING_TREASURE.TreasureConditionItem), only before
/// GREAT_BUILDING.TreasureCloseTime. The current client never sends it and it has no message of its own: it carries the
/// product harvest request {building_id} and answers with the product harvest reply shape.
/// </summary>
[Packet(PacketType.ClientGameHarvestGreatBuildingTreasureFromBuilding)]
public sealed class HarvestGreatBuildingTreasureFromBuildingHandler(
    GreatBuildingService buildings,
    InventoryService inventory,
    GameTables data) : PacketHandler<CLIENT_GAME_HARVEST_PRODUCTS_FROM_BUILDING>
{
    private const uint GainTypeItem = GreatBuildingService.NeedTypeItem;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HARVEST_PRODUCTS_FROM_BUILDING req)
    {
        var reply = new GAME_CLIENT_HARVEST_PRODUCTS_FROM_BUILDING { BuildingId = req.BuildingId };
        var buildingId = (int)req.BuildingId;
        var definition = buildings.Def(buildingId);
        if (ctx.Session.CharacterId is not { } characterId || definition is null)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotFoundBuilding;
            await Reply(ctx, reply);
            return;
        }

        var treasure = data.Table("GREAT_BUILDING_TREASURE")
            .Where("TreasureGroupId", definition.Int("TreasureGroupId"))
            .OrderBy(row => row.Int("RowId"))
            .FirstOrDefault();
        var building = await buildings.GetAsync(characterId, buildingId);

        if (!building.Opened)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotOpenedBuilding;
        }
        else if (treasure is null)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotFoundTableData;
        }
        else if (building.TreasureCount <= 0 || Closed(definition))
        {
            reply.Result = (uint)PacketError.GreatBuildingCanNotHarvest;
        }
        else
        {
            await HarvestAsync(ctx, characterId, building, treasure, reply);
        }

        await Reply(ctx, reply);
    }

    private async Task HarvestAsync(
        PacketContext ctx,
        long characterId,
        BuildingProgress building,
        CsvRow treasure,
        GAME_CLIENT_HARVEST_PRODUCTS_FROM_BUILDING reply)
    {
        var itemIndex = treasure.Int("TreasureConditionItem");
        var count = building.TreasureCount;
        var item = await inventory.AddItemAsync(characterId, itemIndex, count);

        building.TreasureCount = 0;
        building.LastHarvestTime = UnixTime.Now;
        await inventory.SaveAsync();
        await buildings.SaveAsync();

        reply.UpdateItem.Add(InventoryService.View(item));
        reply.GainType = GainTypeItem;
        reply.RewardId = (uint)itemIndex;
        reply.RewardCount = (uint)count;
        reply.LastHarvestTime = (ulong)building.LastHarvestTime;

        var notification = new GAME_CLIENT_GREAT_BUILDING_TREASURE_NOTIFICATION
        {
            BuildingId = reply.BuildingId,
            HarvestItemIndex = itemIndex,
            HarvestItemCount = count,
        };
        await ctx.SendAsync(PacketType.GameClientGreatBuildingTreasureNotification, notification);
    }

    /// <summary>GREAT_BUILDING.TreasureCloseTime ("yyyy-MM-dd HH:mm:ss", "0" = never): no treasure after it.</summary>
    private static bool Closed(CsvRow definition)
    {
        const DateTimeStyles asUtc = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
        var closeText = definition["TreasureCloseTime"];
        var parsed = DateTime.TryParse(closeText, CultureInfo.InvariantCulture, asUtc, out var closeTime);

        return parsed && DateTime.UtcNow >= closeTime;
    }

    private static Task Reply(PacketContext ctx, GAME_CLIENT_HARVEST_PRODUCTS_FROM_BUILDING reply) =>
        ctx.SendAsync(PacketType.GameClientHarvestGreatBuildingTreasureFromBuilding, reply);
}
