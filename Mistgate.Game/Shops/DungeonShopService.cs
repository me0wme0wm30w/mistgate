using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Shops;

/// <summary>Dungeon shops.</summary>
public sealed class DungeonShopService(GameTables data, ShopRewardService rewards, ContentProgressService progress)
{
    public async Task<(int Result, RewardBag Bag)> BuyDungeonShopAsync(long characterId, int groupId, int shopId, int count)
    {
        var bag = new RewardBag();
        count = Math.Max(1, count);

        var goods = data.Table("DUNGEON_SHOP").Find("DGShopId", shopId);
        if (goods is null || (groupId > 0 && goods.Int("DGShopGroup") != groupId))
        {
            return ((int)PacketError.ShopNotBuyId, bag);
        }

        var costId = goods.Long("DGShopItemBuyCostTypeSub");
        var cost = goods.Long("DGShopItemBuyCostValue") * count;
        if (!await rewards.SpendAsync(characterId, costId, cost, bag))
        {
            return ((int)PacketError.ShopSmallCostValue, bag);
        }

        var itemCount = Math.Max(1, goods.Long("DGShopItemCnt")) * count;
        await rewards.GrantAsync(characterId, goods.Long("DGShopItemId"), itemCount, bag);

        var bought = await progress.GetAsync(characterId, ContentKinds.DungeonShopLimit, shopId);
        ShopLimitService.Count(bought, count);
        await rewards.SaveAsync();

        return (0, bag);
    }
}
