using Mistgate.Domain.Content;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Shops;

/// <summary>
/// Gacha (GACHA_INFO -> GACHA_GROUP (GroupRate) -> GACHA_LIST (ItemRate, per-class item ids)).
/// A pull pays the summon ticket (BuyItemId) when the character has enough, otherwise the money price (MoneyId); the
/// client may ask for the money price, but only in the row's own currency. Rows without a ticket, a price or free pulls
/// are not pulled here.
/// Daily pull counts persist as ContentProgress (kind gacha, key GachaType).
/// </summary>
public sealed class GachaService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    PlayDataService playData)
{
    private const int ManyPullCount = 10;

    public IEnumerable<CsvRow> Infos => data.Table("GACHA_INFO").Rows;

    public CsvRow? Info(long gachaType)
    {
        return Infos
            .Where(row => row.Int("GachaType") == gachaType)
            .OrderBy(EventLast)
            .FirstOrDefault();
    }

    public async Task<_gacha_info> ViewAsync(long characterId, CsvRow info)
    {
        var dailyProgress = await progress.FindAsync(characterId, ContentKinds.Gacha, info.Int("GachaType"));
        var now = UnixTime.Now;
        var isToday = dailyProgress is not null && ContentProgressService.SameDay(dailyProgress.Time, now);
        var freeUsedToday = isToday ? (int)dailyProgress!.Value : 0;
        var pulledToday = isToday ? (int)dailyProgress!.Value2 : 0;

        return new _gacha_info
        {
            GachaType = info.Int("GachaType"),
            FreeType = info.Int("CountType"),
            FreeCount = Math.Max(0, info.Int("Count") - freeUsedToday),
            FreeTime = (ulong)ContentProgressService.NextDay(now),
            DayGoldPullCount = pulledToday,
            DayGoldPullTime = (ulong)(dailyProgress?.Time ?? 0),
            LimitGachaCount = pulledToday,
            NextLimitResetTime = (ulong)ContentProgressService.NextDay(now),
        };
    }

    public async Task<List<_gacha_info>> AllAsync(long characterId)
    {
        var infos = Infos
            .GroupBy(row => row.Int("GachaType"))
            .Select(type => type.OrderBy(EventLast).First());

        var views = new List<_gacha_info>();
        foreach (var info in infos)
        {
            views.Add(await ViewAsync(characterId, info));
        }

        return views;
    }

    /// <summary>One roll: group by GroupRate, then entry by ItemRate; item id picked for the class.</summary>
    public (long ItemId, long Count)? Roll(int groupId, int classId)
    {
        var groups = data.Table("GACHA_GROUP").Where("GroupId", groupId).ToList();
        var group = RewardService.Pick(groups, row => row.Long("GroupRate"));
        if (group is null)
        {
            return null;
        }

        var entries = data.Table("GACHA_LIST").Where("ListGroupId", group.Long("ListGroupId")).ToList();
        var entry = RewardService.Pick(entries, row => row.Long("ItemRate"));
        if (entry is null)
        {
            return null;
        }

        var classItemIds = RewardService.Longs(entry, "ItemId");
        if (classItemIds.Length == 0)
        {
            return null;
        }

        var itemId = classItemIds[Math.Clamp(classId - 1, 0, classItemIds.Length - 1)];

        return (itemId, Math.Max(1, entry.Long("Value")));
    }

    public async Task<(int Result, RewardBag Bag, _gacha_info? Info)> PullAsync(
        long characterId, long gachaType, bool many, uint moneyType)
    {
        var bag = new RewardBag();
        var info = Info(gachaType);
        if (info is null || !IsPurchasable(info))
        {
            return ((int)PacketError.GachaPullFailWrongType, bag, null);
        }

        var levelLimit = info.Int("Level_Limited");
        if (levelLimit > 0 && await rewards.LevelAsync(characterId) < levelLimit)
        {
            return ((int)PacketError.GachaPullFailNotEnoughLevel, bag, null);
        }

        var dailyProgress = await progress.GetAsync(characterId, ContentKinds.Gacha, info.Int("GachaType"));
        var now = UnixTime.Now;
        if (!ContentProgressService.SameDay(dailyProgress.Time, now))
        {
            dailyProgress.Value = 0;
            dailyProgress.Value2 = 0;
        }

        var pulls = many ? ManyPullCount : 1;
        var dayMax = info.Long("DayMaxValue");
        if (dayMax > 0 && dailyProgress.Value2 + pulls > dayMax)
        {
            return ((int)PacketError.GachaPullFailOverDayCountGold, bag, null);
        }

        if (!await PayAsync(characterId, info, dailyProgress, many, moneyType, bag))
        {
            return ((int)PacketError.GachaPullFailSmallCostMoney, bag, null);
        }

        var classId = await rewards.ClassIdAsync(characterId);
        var results = new List<_simple_item_info>();

        for (var pull = 0; pull < pulls; pull++)
        {
            if (Roll(info.Int("GroupId"), classId) is not { } rolled)
            {
                return ((int)PacketError.GachaPullFailRewardItemIsNull, bag, null);
            }

            await rewards.GrantAsync(characterId, rolled.ItemId, rolled.Count * Math.Max(1, info.Long("GetValue")), bag);
            results.Add(new _simple_item_info { Itemindex = (int)rolled.ItemId, Itemcount = (int)rolled.Count });
        }

        bag.Granted.Clear();
        bag.Granted.AddRange(results);

        dailyProgress.Value2 += pulls;
        dailyProgress.Time = now;
        ContentProgressService.Touch(dailyProgress);
        await playData.TrackAsync(null, characterId, PlayDataEvents.GachaSummoned(info.Int("GachaType")), pulls);
        await rewards.SaveAsync();

        return (0, bag, await ViewAsync(characterId, info));
    }

    /// <summary>Pays for a pull: a free single pull first, then ticket items, then money.</summary>
    private async Task<bool> PayAsync(
        long characterId, CsvRow info, ContentProgress dailyProgress, bool many, uint moneyType, RewardBag bag)
    {
        var freeCount = info.Int("Count");
        if (!many && freeCount > 0 && dailyProgress.Value < freeCount)
        {
            dailyProgress.Value++;
            return true;
        }

        var ticket = info.Long(many ? "BuyItemId_Many" : "BuyItemId");
        var ticketCount = info.Long(many ? "BuyItemValue_Many" : "BuyItemValue");
        var money = info.Long("MoneyId");
        var price = info.Long(many ? "MoneyValue_Many" : "MoneyValue");
        var hasTicket = ticket > 0 && ticketCount > 0;
        var hasPrice = money > 0 && price > 0;

        if (moneyType != 0 && moneyType != money)
        {
            return false;
        }

        if (moneyType == 0 && hasTicket && await rewards.BalanceAsync(characterId, ticket) >= ticketCount)
        {
            if (await rewards.SpendAsync(characterId, ticket, ticketCount, bag))
            {
                return true;
            }
        }

        if (hasPrice)
        {
            return await rewards.SpendAsync(characterId, money, price, bag);
        }

        return hasTicket && await rewards.SpendAsync(characterId, ticket, ticketCount, bag);
    }

    /// <summary>A row that can be pulled from the gacha screen: it has a ticket, a money price or free pulls.</summary>
    private static bool IsPurchasable(CsvRow info)
    {
        var hasTicket = info.Long("BuyItemId") > 0 || info.Long("BuyItemId_Many") > 0;
        var hasPrice = info.Long("MoneyId") > 0 && (info.Long("MoneyValue") > 0 || info.Long("MoneyValue_Many") > 0);

        return hasTicket || hasPrice || info.Int("Count") > 0;
    }

    /// <summary>Sort key that puts the permanent gacha (EventId 0) before event variants.</summary>
    private static int EventLast(CsvRow row) => row.Int("EventId") == 0 ? 0 : 1;
}
