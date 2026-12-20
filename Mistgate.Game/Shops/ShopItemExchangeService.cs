using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Shops;

/// <summary>Item exchange shops (SHOP_ITEM): costs NeedCostId01/02 for ResultItemId.</summary>
public sealed class ShopItemExchangeService(GameTables data, ShopRewardService rewards, ContentProgressService progress)
{
    private const int CostSlots = 2;

    public List<_shop_item_data> ShopItems(long shopId)
    {
        return data.Table("SHOP_ITEM")
            .Where("ShopId", shopId)
            .Select(ShopItemView)
            .ToList();
    }

    public async Task<(int Result, RewardBag Bag)> BuyShopItemAsync(long characterId, long shopItemId, int count)
    {
        var bag = new RewardBag();
        count = Math.Max(1, count);

        var row = data.Table("SHOP_ITEM").Find("ShopItemId", shopItemId);
        if (row is null)
        {
            return ((int)PacketError.ShopNotBuyId, bag);
        }

        for (var slot = 1; slot <= CostSlots; slot++)
        {
            var costId = row.Long($"NeedCostId0{slot}");
            var costAmount = row.Long($"NeedCostCount0{slot}") * count;

            if (!await rewards.SpendAsync(characterId, costId, costAmount, bag))
            {
                return ((int)PacketError.ShopSmallCostValue, bag);
            }
        }

        var resultCount = Math.Max(1, row.Long("ResultItemIdCount")) * count;
        await rewards.GrantAsync(characterId, row.Long("ResultItemId"), resultCount, bag);

        var limit = await progress.GetAsync(characterId, ContentKinds.ShopItemLimit, shopItemId);
        ShopLimitService.Count(limit, count);

        await rewards.SaveAsync();

        return (0, bag);
    }

    private static _shop_item_data ShopItemView(CsvRow row)
    {
        var view = new _shop_item_data
        {
            TblShopItemId = (uint)row.Int("ShopItemId"),
            ResultItemIndex = (uint)row.Long("ResultItemId"),
            ResultItemCount = (uint)row.Int("ResultItemIdCount"),
        };

        for (var slot = 1; slot <= CostSlots; slot++)
        {
            var costId = row.Long($"NeedCostId0{slot}");
            if (costId <= 0)
            {
                continue;
            }

            view.NeedCostDataList.Add(new _shop_item_cost
            {
                CostType = (uint)costId,
                CostValue = row.Long($"NeedCostCount0{slot}"),
            });
        }

        return view;
    }
}
