using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Shops;

/// <summary>
/// UI / cash shop: goods, version, buy limits and purchases. Real-money goods (no money id) are free on this server.
/// </summary>
public sealed class UiShopService(
    GameTables data,
    ShopRewardService rewards,
    ContentProgressService progress,
    ShopLimitService limits,
    PeriodGoodsService periods)
{
    private const int MaxBuyCount = 999;
    private const int MoneyGoodsType = 1;
    private const int PeriodGoodsType = 7;

    /// <summary>Table revision used as the UI shop tab / goods / package version.</summary>
    public int Version { get; } = ReadVersion(data);

    public IReadOnlyList<CsvRow> AllUiGoods => data.Table("UI_SHOP_GOODS").Rows;

    public CsvRow? UiGoods(long goodsId) => data.Table("UI_SHOP_GOODS").Find("GoodsId", goodsId);

    public static _shop_ui_limit_buy_item_data UiLimit(ContentProgress limit) => new()
    {
        BuyId = (uint)limit.Key,
        BuyCount = (uint)limit.Value,
        LastBuyCountTime = (int)limit.Time,
        ResetTime = ContentProgressService.PeriodEnd((int)limit.Value2, limit.Time == 0 ? UnixTime.Now : limit.Time),
    };

    public async Task<List<_shop_ui_limit_buy_item_data>> UiLimitsAsync(long characterId)
    {
        var bought = await progress.ListAsync(characterId, ContentKinds.UiShopLimit);

        foreach (var limit in bought)
        {
            ContentProgressService.ResetIfExpired(limit, (int)limit.Value2);
        }

        return bought
            .Where(limit => limit.Value > 0)
            .Select(UiLimit)
            .ToList();
    }

    /// <summary>
    /// Buy UI shop goods: money, items, packages or period goods. Real-money goods are free.
    /// </summary>
    public async Task<(int Result, RewardBag Bag, _period_goods_data? Period)> BuyUiAsync(
        long characterId,
        long goodsId,
        int count)
    {
        var bag = new RewardBag();
        count = Math.Clamp(count, 1, MaxBuyCount);

        var goods = UiGoods(goodsId);
        if (goods is null)
        {
            return ((int)PacketError.ShopNotBuyId, bag, null);
        }

        var minimumLevel = goods.Int("LimitLevelMin");
        if (minimumLevel > 0 && await rewards.LevelAsync(characterId) < minimumLevel)
        {
            return ((int)PacketError.ShopLimitLevel, bag, null);
        }

        var limit = await limits.CheckLimitAsync(
            characterId,
            ContentKinds.UiShopLimit,
            goodsId,
            goods.Int("LimitCountType"),
            goods.Int("LimitCountValue"),
            count);

        if (limit is null)
        {
            return ((int)PacketError.ShopLimitBuyCount, bag, null);
        }

        if (!await rewards.SpendAsync(characterId, goods.Long("MoneyId"), goods.Long("MoneyIValue") * count, bag))
        {
            return ((int)PacketError.ShopSmallCostValue, bag, null);
        }

        var period = await GrantGoodsAsync(characterId, goods, goodsId, count, bag);

        var bonusCount = goods.Long("BonusCount1") * count;
        await rewards.GrantAsync(characterId, goods.Long("BonusId1"), bonusCount, bag, goods.Int("BonusType1"));
        await rewards.GrantAsync(characterId, goods.Long("MileageId"), goods.Long("MileageValue") * count, bag);

        ShopLimitService.Count(limit, count);
        await rewards.SaveAsync();

        return (0, bag, period);
    }

    private static int ReadVersion(GameTables data)
    {
        try
        {
            var revision = File.ReadAllText(Path.Combine(data.TablesDir, "REVISION")).Trim();

            return int.TryParse(revision, out var version) ? version : 1;
        }
        catch
        {
            return 1;
        }
    }

    /// <summary>Grants what the goods sell; returns the period goods started, if that is what they sell.</summary>
    private async Task<_period_goods_data?> GrantGoodsAsync(
        long characterId,
        CsvRow goods,
        long goodsId,
        int count,
        RewardBag bag)
    {
        var commodity = goods.Long("GoodsCommodityId");
        var value = Math.Max(1, goods.Long("GoodsValue"));

        switch (goods.Int("GoodsType"))
        {
            case MoneyGoodsType:
                await rewards.GrantAsync(characterId, commodity, value * count, bag, RewardService.TypeMoney);
                return null;

            case PeriodGoodsType:
                return await periods.StartPeriodAsync(characterId, (int)commodity, (int)goodsId, bag);

            default:
                if (!await rewards.GrantPackageAsync(characterId, commodity, (int)value * count, bag))
                {
                    await rewards.GrantAsync(characterId, commodity, value * count, bag);
                }

                return null;
        }
    }
}
