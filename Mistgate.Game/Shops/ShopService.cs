using System.Globalization;
using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Shops;

/// <summary>
/// NPC shops (NPC_SHOP_LIST/NPC_SHOP_GOODS, SHOP_LIST/SHOP_GOODS): shop info, the goods on offer per refresh, refresh and buy.
/// The other shops have their own services (ShopItemExchange, DungeonShop, GuildShop, UiShop, PeriodGoods, DailyRoundShop,
/// Cashbag); purchase limits are ShopLimitService. Cash (real-money, MoneyId 0) goods are free on this server.
/// </summary>
public sealed class ShopService(GameTables data, ShopRewardService rewards, ContentProgressService progress, ShopLimitService limits)
{
    private const int GoodsGroupSlots = 3;
    private const int BonusSlots = 3;

    /// <summary>NPC_SHOP_LIST stores goods groups as an index within the shop: the real group is ShopId * this + index.</summary>
    private const long ShopGroupFactor = 10000;

    /// <summary>Shop list row: NPC_SHOP_LIST first, then SHOP_LIST. <paramref name="shopGoods"/> = goods live in SHOP_GOODS.</summary>
    public CsvRow? ShopRow(long shopId, out bool shopGoods)
    {
        shopGoods = false;

        var npcShop = data.Table("NPC_SHOP_LIST").Find("ShopId", shopId);
        if (npcShop is not null)
        {
            return npcShop;
        }

        shopGoods = true;

        return data.Table("SHOP_LIST").Find("ShopId", shopId);
    }

    public _shop_npc_data ShopInfo(CsvRow row, long refreshCount, bool eventShop = false)
    {
        return new _shop_npc_data
        {
            ShopId = (uint)row.Int("ShopId"),
            ShopType = (uint)row.Int("Type"),
            OpenTime = (uint)row.Int("OpenTime"),
            CloseTime = (uint)row.Int("CloseTime"),
            RefreshTime = (uint)RewardService.Longs(row, "RefreshTime").FirstOrDefault(),
            RefreshPermission = row.Int("RefreshPermission") > 0,
            RefreshMoneyType = (uint)row.Int("RefreshMoneyType"),
            RefreshMoneyValue = (uint)row.Int("RefreshMoneyValue"),
            RefreshMoneyIncrease = row.Long("RefreshMoneyIncrease"),
            RefreshCount = (uint)refreshCount,
            DisplayUi = (uint)row.Int("DisplayUi"),
            IsEventShop = eventShop || row.Int("EventType") > 0,
        };
    }

    /// <summary>Goods rows of a shop (GoodsGroupId1..3, an absolute group id or an index under ShopId * 10000). GoodsSelect 1 = all goods of the group; otherwise GoodsCount picked (RandomRate) per refresh.</summary>
    public List<CsvRow> ShopGoods(CsvRow shop, bool shopGoods, long characterId, long refreshCount)
    {
        var table = data.Table(shopGoods ? "SHOP_GOODS" : "NPC_SHOP_GOODS");
        var offered = new List<CsvRow>();

        for (var slot = 1; slot <= GoodsGroupSlots; slot++)
        {
            var groupId = shop.Int($"GoodsGroupId{slot}");
            if (groupId == 0)
            {
                continue;
            }

            var goods = table.Where("GoodsGroupId", groupId).ToList();
            if (goods.Count == 0 && groupId < ShopGroupFactor)
            {
                goods = table.Where("GoodsGroupId", shop.Long("ShopId") * ShopGroupFactor + groupId).ToList();
            }

            var pickCount = shop.Int($"GoodsCount{slot}");
            if (shop.Int($"GoodsSelect{slot}") <= 1 || pickCount <= 0 || pickCount >= goods.Count)
            {
                offered.AddRange(goods);
                continue;
            }

            // Seeded per character, shop, refresh and slot so the same refresh always offers the same goods.
            var random = new Random(HashCode.Combine(characterId, shop.Int("ShopId"), refreshCount, slot));
            offered.AddRange(PickWeighted(goods, pickCount, random));
        }

        return offered;
    }

    public static _shop_npc_item_data NpcItem(CsvRow row, bool shopGoods) => shopGoods ? ShopGoodsItem(row) : NpcShopGoodsItem(row);

    /// <summary>Shop info + its goods for a character (refresh count from ContentProgress).</summary>
    public async Task<(_shop_npc_data Info, List<_shop_npc_item_data> Items)?> NpcShopAsync(long characterId, long shopId)
    {
        var shop = ShopRow(shopId, out var shopGoods);
        if (shop is null)
        {
            return null;
        }

        var refresh = await progress.FindAsync(characterId, ContentKinds.NpcShopRefresh, shopId);
        var refreshCount = refresh?.Value ?? 0;
        var items = ShopGoods(shop, shopGoods, characterId, refreshCount)
            .Select(goods => NpcItem(goods, shopGoods))
            .ToList();

        return (ShopInfo(shop, refreshCount), items);
    }

    /// <summary>Re-roll a shop's random goods (pays RefreshMoneyType x (value + increase*count)).</summary>
    public async Task<(int Result, RewardBag Bag)> RefreshNpcShopAsync(long characterId, long shopId)
    {
        var bag = new RewardBag();
        var shop = ShopRow(shopId, out _);
        if (shop is null)
        {
            return ((int)PacketError.ShopNotBuyId, bag);
        }

        if (shop.Int("RefreshPermission") <= 0)
        {
            return ((int)PacketError.ShopUnableProduct, bag);
        }

        var refresh = await progress.GetAsync(characterId, ContentKinds.NpcShopRefresh, shopId);
        if (!ContentProgressService.SameDay(refresh.Time, UnixTime.Now))
        {
            refresh.Value = 0;
        }

        var price = shop.Long("RefreshMoneyValue") + shop.Long("RefreshMoneyIncrease") * refresh.Value;
        if (!await rewards.SpendAsync(characterId, shop.Long("RefreshMoneyType"), price, bag))
        {
            return ((int)PacketError.ShopSmallCostValue, bag);
        }

        refresh.Value++;
        refresh.Time = UnixTime.Now;
        ContentProgressService.Touch(refresh);
        await rewards.SaveAsync();

        return (0, bag);
    }

    /// <summary>Buy NPC shop goods: limit check, pay MoneyId x MoneyIValue x count, grant commodity x GoodsCount x count.</summary>
    public async Task<(int Result, RewardBag Bag)> BuyNpcAsync(long characterId, long shopId, long goodsId, int count)
    {
        var bag = new RewardBag();
        count = Math.Max(1, count);

        var shop = ShopRow(shopId, out var shopGoods);
        var goods = data.Table(shopGoods ? "SHOP_GOODS" : "NPC_SHOP_GOODS").Find("GoodsId", goodsId);
        if (shop is null || goods is null)
        {
            return ((int)PacketError.ShopNotBuyId, bag);
        }

        if (!await IsOfferedAsync(characterId, shopId, shop, shopGoods, goodsId))
        {
            return ((int)PacketError.ShopNotBuyId, bag);
        }

        var levelLimit = shopGoods ? goods.Int("LimitLevelMin") : goods.Int("LimitLevel");
        if (levelLimit > 0 && await rewards.LevelAsync(characterId) < levelLimit)
        {
            return ((int)PacketError.ShopLimitLevel, bag);
        }

        var limit = await limits.CheckLimitAsync(
            characterId,
            ContentKinds.NpcShopLimit,
            goodsId,
            goods.Int("LimitCountType"),
            goods.Int("LimitCountValue"),
            count);
        if (limit is null)
        {
            return ((int)PacketError.ShopLimitBuyCount, bag);
        }

        if (!await rewards.SpendAsync(characterId, goods.Long("MoneyId"), goods.Long("MoneyIValue") * count, bag))
        {
            return ((int)PacketError.ShopSmallCostValue, bag);
        }

        var perPurchase = Math.Max(1, goods.Long("GoodsCount"));
        await rewards.GrantAsync(characterId, goods.Long("GoodsCommodityId"), perPurchase * count, bag);

        if (shopGoods)
        {
            await GrantBonusesAsync(characterId, goods, count, bag);
        }

        ShopLimitService.Count(limit, count);
        await rewards.SaveAsync();

        return (0, bag);
    }

    /// <summary>Table time: unix seconds or an invariant UTC date.</summary>
    public static long ParseTime(string text)
    {
        if (long.TryParse(text, out var unixSeconds))
        {
            return unixSeconds;
        }

        var styles = DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal;
        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, styles, out var date))
        {
            return 0;
        }

        return new DateTimeOffset(date, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    /// <summary>Only goods this shop actually offers count: its goods groups and the current random pick.</summary>
    private async Task<bool> IsOfferedAsync(long characterId, long shopId, CsvRow shop, bool shopGoods, long goodsId)
    {
        var refresh = await progress.FindAsync(characterId, ContentKinds.NpcShopRefresh, shopId);
        var refreshCount = refresh?.Value ?? 0;

        return ShopGoods(shop, shopGoods, characterId, refreshCount).Any(offered => offered.Long("GoodsId") == goodsId);
    }

    private async Task GrantBonusesAsync(long characterId, CsvRow goods, int count, RewardBag bag)
    {
        for (var slot = 1; slot <= BonusSlots; slot++)
        {
            await rewards.GrantAsync(
                characterId,
                goods.Long($"BonusId{slot}"),
                goods.Long($"BonusCount{slot}") * count,
                bag,
                goods.Int($"BonusType{slot}"));
        }
    }

    /// <summary>Picks <paramref name="count"/> distinct goods, each weighted by RandomRate (minimum weight 1).</summary>
    private static List<CsvRow> PickWeighted(List<CsvRow> goods, int count, Random random)
    {
        var picked = new List<CsvRow>();
        var pool = goods.ToList();

        while (picked.Count < count && pool.Count > 0)
        {
            var totalWeight = pool.Sum(Weight);
            var roll = random.NextInt64(totalWeight);
            var choice = pool[^1];

            foreach (var candidate in pool)
            {
                var weight = Weight(candidate);
                if (roll < weight)
                {
                    choice = candidate;
                    break;
                }

                roll -= weight;
            }

            picked.Add(choice);
            pool.Remove(choice);
        }

        return picked;
    }

    private static long Weight(CsvRow goods) => Math.Max(1, goods.Long("RandomRate"));

    private static _shop_npc_item_data ShopGoodsItem(CsvRow row)
    {
        return new _shop_npc_item_data
        {
            GoodsGroupId = (uint)row.Int("GoodsGroupId"),
            GoodsId = (uint)row.Int("GoodsId"),
            CommodityId = (uint)row.Long("GoodsCommodityId"),
            CommodityType = row.Int("GoodsType"),
            CommodityCount = row.Int("GoodsCount"),
            CountAdjustMin = (uint)row.Int("GoodsCountAdjustMin"),
            CountAdjustMax = (uint)row.Int("GoodsCountAdjustMax"),
            MoneyId = (uint)row.Long("MoneyId"),
            MoneyValue = row.Long("MoneyIValue"),
            LimitTarget = (uint)row.Int("LimitTarget"),
            LimitCountType = (uint)row.Int("LimitCountType"),
            LimitCountValue = (uint)row.Int("LimitCountValue"),
            OrderNum = (uint)row.Int("OrderNum"),
            PopUpType = row.Int("PopUpType"),
            LimitLevel = row.Int("LimitLevelMin"),
        };
    }

    private static _shop_npc_item_data NpcShopGoodsItem(CsvRow row)
    {
        return new _shop_npc_item_data
        {
            GoodsGroupId = (uint)row.Int("GoodsGroupId"),
            GoodsId = (uint)row.Int("GoodsId"),
            CommodityId = (uint)row.Long("GoodsCommodityId"),
            CommodityType = row.Int("GoodsCommodityType"),
            CommodityCount = row.Int("GoodsCount"),
            CountAdjustMin = (uint)row.Int("GoodsCountAdjustMin"),
            CountAdjustMax = (uint)row.Int("GoodsCountAdjustMax"),
            MoneyId = (uint)row.Long("MoneyId"),
            MoneyValue = row.Long("MoneyIValue"),
            LimitTarget = (uint)row.Int("LimitTarget"),
            LimitCountType = (uint)row.Int("LimitCountType"),
            LimitCountValue = (uint)row.Int("LimitCountValue"),
            OrderNum = (uint)row.Int("OrderNum"),
            PopUpType = row.Int("PopUpType"),
            PopUpCount = row.Int("PopUpCount"),
            SellType = row.Int("SellType"),
            SellId = (int)row.Long("SellId"),
            SellValue = row.Int("SellValue"),
            LimitLevel = row.Int("LimitLevel"),
        };
    }
}
