using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Treasure upgrades: a treasure item (GREAT_BUILDING_TREASURE.TreasureConditionItem) is turned into the product of the
/// ITEM_MAKE recipe the request names, whose special material is that treasure. The recipe's materials and costs are
/// taken with it; items the request lists must be materials of the recipe, with a count of at least one.
/// </summary>
public sealed class GreatBuildingTreasureService(GameTables data, ItemOpsService itemOps)
{
    private const int MaterialSlots = 4;
    private const int CostSlots = 2;

    public async Task<(int Result, ItemChanges Changes, InventoryItem? Reward)> UpgradeAsync(
        long characterId,
        CLIENT_GAME_UPGRADE_GREAT_BUILDING_TREASURE request)
    {
        var changes = new ItemChanges();
        var treasure = await itemOps.FindAsync(characterId, request.UpgradeItemUid);
        var recipe = treasure is null ? null : Recipe(treasure, request.ItemMakeId);
        if (treasure is null || recipe is null)
        {
            return ((int)PacketError.GreatBuildingNotFoundTableData, changes, null);
        }

        var materials = ItemOpsService.Pairs(recipe, "MaterialUse{0:00}Id", "MaterialItem{0:00}Count", MaterialSlots);
        if (!await ListsOnlyRecipeMaterialsAsync(characterId, request.UseItemList, materials))
        {
            return ((int)PacketError.ItemNotEnoughCount, changes, null);
        }

        var costs = ItemOpsService.Pairs(recipe, "NeedCost{0:00}Id", "NeedCost{0:00}Count", CostSlots);
        var result = await itemOps.ChargeAsync(
            characterId,
            changes,
            materials: materials,
            costs: costs,
            uids: [(request.UpgradeItemUid, 1)],
            exclude: [treasure.Id]);
        if (result != ItemOpsService.Ok)
        {
            return (result, changes, null);
        }

        var reward = await itemOps.GiveItemAsync(characterId, recipe.Int("ItemId"), Math.Max(1, recipe.Int("MakeCount")), changes);

        return (ItemOpsService.Ok, changes, reward);
    }

    /// <summary>The ITEM_MAKE row <paramref name="makeId"/> when it turns this treasure into something, else null.</summary>
    private CsvRow? Recipe(InventoryItem treasure, int makeId)
    {
        var isTreasure = data.Table("GREAT_BUILDING_TREASURE").Find("TreasureConditionItem", treasure.ItemIndex) is not null;
        var recipe = makeId > 0 ? data.Table("ITEM_MAKE").Find("ItemMakeId", makeId) : null;

        var madeFromTreasure = recipe is not null && itemOps.Matches(treasure, recipe.Int("SpecialMaterialUse01Id"));

        return isTreasure && madeFromTreasure ? recipe : null;
    }

    private async Task<bool> ListsOnlyRecipeMaterialsAsync(
        long characterId,
        IEnumerable<_use_item> uses,
        List<(int Id, long Count)> materials)
    {
        foreach (var use in uses)
        {
            var item = use.Count > 0 ? await itemOps.FindAsync(characterId, use.ItemUid) : null;
            if (item is null || item.IsEquipped || !materials.Any(material => itemOps.Matches(item, material.Id)))
            {
                return false;
            }
        }

        return true;
    }
}
