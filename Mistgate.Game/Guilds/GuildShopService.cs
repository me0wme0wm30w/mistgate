using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.Game.Shops;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>Guild shop (GUILD_SHOP): goods, per-character buy limits and purchases.</summary>
public sealed class GuildShopService(
    GameTables data,
    ShopRewardService rewards,
    ContentProgressService progress,
    ShopLimitService limits)
{
    public IReadOnlyList<CsvRow> GuildGoods => data.Table("GUILD_SHOP").Rows;

    public async Task<List<_guild_shop_limit_buy_item_data>> GuildLimitsAsync(long characterId)
    {
        var limitRows = await progress.ListAsync(characterId, ContentKinds.GuildShopLimit);

        return limitRows.Select(GuildLimit).ToList();
    }

    public static _guild_shop_limit_buy_item_data GuildLimit(ContentProgress limit)
    {
        return new _guild_shop_limit_buy_item_data
        {
            GuildShopId = (uint)limit.Key,
            BuyCount = (uint)limit.Value,
            LastBuyCountTime = limit.Time,
        };
    }

    /// <summary>Buy guild shop goods (GoodsIndex = GuildShopId). Pays GuildShopItemBuyCostTypeSub x value.</summary>
    public async Task<(int Result, RewardBag Bag, ContentProgress? Limit)> BuyGuildShopAsync(
        long characterId,
        int goodsIndex,
        int count)
    {
        var bag = new RewardBag();
        count = Math.Max(1, count);

        var goods = data.Table("GUILD_SHOP").Find("GuildShopId", goodsIndex);
        if (goods is null)
        {
            return ((int)PacketError.ShopNotBuyId, bag, null);
        }

        var limit = await limits.CheckLimitAsync(
            characterId,
            ContentKinds.GuildShopLimit,
            goodsIndex,
            goods.Int("BuyLimitType"),
            goods.Int("BuyLimitCount"),
            count);

        if (limit is null)
        {
            return ((int)PacketError.ShopLimitBuyCount, bag, null);
        }

        var price = goods.Long("GuildShopItemBuyCostValue") * count;
        if (!await rewards.SpendAsync(characterId, goods.Long("GuildShopItemBuyCostTypeSub"), price, bag))
        {
            return ((int)PacketError.ShopSmallCostValue, bag, null);
        }

        var itemCount = Math.Max(1, goods.Long("GuildShopItemCnt")) * count;
        await rewards.GrantAsync(characterId, goods.Long("GuildShopItemId"), itemCount, bag);
        ShopLimitService.Count(limit, count);

        await AddPurchaseLogAsync(characterId, goodsIndex, count);
        await rewards.SaveAsync();

        return (0, bag, limit);
    }

    /// <summary>One log row per purchase, keyed by time in milliseconds plus a random suffix to keep keys unique.</summary>
    private async Task AddPurchaseLogAsync(long characterId, int goodsIndex, int count)
    {
        var key = UnixTime.Now * 1000 + Random.Shared.Next(1000);

        var log = await progress.GetAsync(characterId, ContentKinds.GuildShopLog, key);
        log.Value = goodsIndex;
        log.Value2 = count;
        log.Time = UnixTime.Now;
    }
}
