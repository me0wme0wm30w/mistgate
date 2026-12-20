using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Shops;

/// <summary>Period goods (UI_SHOP_PERIOD): start on purchase, daily rewards, owned list.</summary>
public sealed class PeriodGoodsService(GameTables data, ShopRewardService rewards, ContentProgressService progress)
{
    private const long SecondsPerDay = 86400;

    public CsvRow? PeriodRow(long periodId) => data.Table("UI_SHOP_PERIOD").Find("PeriodId", periodId);

    private async Task GrantPeriodRewardAsync(long characterId, CsvRow row, string prefix, RewardBag bag)
    {
        var types = RewardService.Longs(row, prefix + "RewardType");
        var ids = RewardService.Longs(row, prefix + "RewardId");
        var counts = RewardService.Longs(row, prefix + "RewardCount");

        for (var i = 0; i < ids.Length; i++)
        {
            var count = i < counts.Length ? counts[i] : 1;
            var type = i < types.Length ? (int)types[i] : 0;

            await rewards.GrantAsync(characterId, ids[i], count, bag, type);
        }
    }

    public async Task<_period_goods_data?> StartPeriodAsync(long characterId, int periodId, int goodsId, RewardBag bag)
    {
        var row = PeriodRow(periodId);
        if (row is null)
        {
            return null;
        }

        var period = await progress.GetAsync(characterId, ContentKinds.PeriodGoods, periodId);
        var now = UnixTime.Now;

        period.Time = now;
        period.Value = 1;
        period.Value2 = goodsId;
        period.Data = now.ToString();
        ContentProgressService.Touch(period);

        await GrantPeriodRewardAsync(characterId, row, "First", bag);
        await GrantPeriodRewardAsync(characterId, row, "Daily", bag);

        return PeriodView(period, row);
    }

    public _period_goods_data PeriodView(ContentProgress period, CsvRow row)
    {
        var days = Math.Max(1, row.Int("Period"));
        var endTime = period.Time + days * SecondsPerDay;
        var lastReceived = LastReceived(period);

        return new _period_goods_data
        {
            PeriodId = (int)period.Key,
            BuyTime = (int)period.Time,
            IsFirstReward = true,
            LastReceiveDailyRewardTime = (int)lastReceived,
            DailyReceiveCount = (int)period.Value,
            IsEnd = UnixTime.Now >= endTime,
            EndTime = (int)endTime,
            TotalEndTime = (int)endTime,
            ResetTime = ContentProgressService.NextDay(UnixTime.Now),
        };
    }

    /// <summary>When the daily reward was last received (kept in the progress row's data).</summary>
    private static long LastReceived(ContentProgress period) =>
        long.TryParse(period.Data, out var lastReceived) ? lastReceived : 0;

    /// <summary>Daily reward of a bought period product. <paramref name="goodsId"/> may be the UI goods id or the period id.</summary>
    public async Task<(int Result, RewardBag Bag, _period_goods_data? View)> ClaimPeriodAsync(long characterId, long goodsId)
    {
        var bag = new RewardBag();

        var periodId = ResolvePeriodId(goodsId);
        var row = PeriodRow(periodId);
        var period = row is null ? null : await progress.FindAsync(characterId, ContentKinds.PeriodGoods, periodId);
        if (row is null || period is null)
        {
            return ((int)PacketError.ShopNotPeriodGoods, bag, null);
        }

        var view = PeriodView(period, row);
        if (view.IsEnd)
        {
            return ((int)PacketError.ShopPeriodGoodsEndTime, bag, view);
        }

        if (ContentProgressService.SameDay(LastReceived(period), UnixTime.Now))
        {
            return ((int)PacketError.ShopPeriodGoodsAlreadyTodayReward, bag, view);
        }

        await GrantPeriodRewardAsync(characterId, row, "Daily", bag);

        period.Value++;
        period.Data = UnixTime.Now.ToString();
        ContentProgressService.Touch(period);
        await rewards.SaveAsync();

        return (0, bag, PeriodView(period, row));
    }

    /// <summary>A UI goods id maps to its period through GoodsCommodityId; a period id is used as is.</summary>
    private long ResolvePeriodId(long goodsId)
    {
        if (PeriodRow(goodsId) is not null)
        {
            return goodsId;
        }

        var goods = data.Table("UI_SHOP_GOODS").Find("GoodsId", goodsId);

        return goods?.Long("GoodsCommodityId") ?? goodsId;
    }

    /// <summary>All period goods the character owns.</summary>
    public async Task<List<_period_goods_data>> PeriodGoodsAsync(long characterId)
    {
        var owned = await progress.ListAsync(characterId, ContentKinds.PeriodGoods);

        return owned
            .Select(period => PeriodRow(period.Key) is { } row ? PeriodView(period, row) : null)
            .OfType<_period_goods_data>()
            .ToList();
    }
}
