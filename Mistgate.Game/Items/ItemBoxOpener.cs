using Mistgate.GameData;

namespace Mistgate.Game.Items;

/// <summary>
/// Opens box items. ITEM.OpenboxRewardType picks the contents table: a fixed package, a weighted random pick or a
/// player-chosen entry.
/// </summary>
internal sealed class ItemBoxOpener(ItemOpsService itemOps, long characterId, int classId, ItemChanges changes)
{
    private const int PackageBox = 1;
    private const int RandomBox = 2;
    private const int SelectBox = 3;

    private const int PackageRewardSlots = 3;
    private const int PackageItemSlots = 7;
    private const int ItemRewardType = 1;

    /// <summary>Returns false when the item is not a box or its contents are missing.</summary>
    public async Task<bool> OpenAsync(CsvRow definition, int count, int selectGetId)
    {
        var boxType = definition.Int("OpenboxRewardType");
        var contentsId = definition.Int("OpenboxRewardId");

        if (boxType == 0 || contentsId == 0)
        {
            return false;
        }

        for (var opened = 0; opened < Math.Max(1, count); opened++)
        {
            var granted = boxType switch
            {
                PackageBox => await OpenPackageAsync(contentsId),
                RandomBox => await OpenRandomAsync(contentsId, Math.Max(1, definition.Int("RandomGetCnt"))),
                SelectBox => await OpenSelectAsync(contentsId, selectGetId),
                _ => false,
            };

            if (!granted)
            {
                return false;
            }
        }

        return true;
    }

    private async Task<bool> OpenPackageAsync(int packageId)
    {
        var package = itemOps.Table("ITEM_PACKAGE").Find("PackageId", packageId);
        if (package is null)
        {
            return false;
        }

        for (var slot = 1; slot <= PackageRewardSlots; slot++)
        {
            await GiveAsync(
                package.Int($"RewardType{slot}"),
                package[$"RewardId{slot}"],
                package.Long($"RewardValue{slot}"),
                package.Int($"RewardSmelting{slot}"));
        }

        for (var slot = 1; slot <= PackageItemSlots; slot++)
        {
            await GiveAsync(
                ItemRewardType,
                package[$"RewardItem{slot}"],
                package.Long($"RewardItemValue{slot}"),
                package.Int($"RewardItemSmelting{slot}"));
        }

        return true;
    }

    private async Task<bool> OpenRandomAsync(int itemId, int picks)
    {
        var candidates = itemOps.Table("ITEM_RANDOM_GET").Where("ItemId", itemId).ToList();
        if (candidates.Count == 0)
        {
            return false;
        }

        for (var pick = 0; pick < picks; pick++)
        {
            var index = ItemOpsService.Pick(candidates, row => row.Int("RewardProbability"));
            var reward = candidates[Math.Max(0, index)];

            await GiveAsync(
                reward.Int("RewardType"),
                reward["RewardId"],
                reward.Long("RewardValue"),
                reward.Int("RewardSmelting"));
        }

        return true;
    }

    private async Task<bool> OpenSelectAsync(int selectGroupId, int selectGetId)
    {
        var options = itemOps.Table("ITEM_SELECT_GET").Where("SelectGroupId", selectGroupId).ToList();
        var chosen = options.FirstOrDefault(option => option.Int("SelectGetId") == selectGetId)
            ?? options.FirstOrDefault();

        if (chosen is null)
        {
            return false;
        }

        await GiveAsync(
            chosen.Int("RewardType"),
            chosen["RewardIds"],
            chosen.Long("RewardValue"),
            chosen.Int("RewardSmelting"));

        return true;
    }

    private Task GiveAsync(int rewardType, string rewardId, long value, int smelting)
    {
        return itemOps.GiveRewardAsync(characterId, classId, rewardType, rewardId, value, changes, smelting);
    }
}
