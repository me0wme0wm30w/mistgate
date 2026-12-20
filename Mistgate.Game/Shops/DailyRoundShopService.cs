using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Shops;

/// <summary>UI shop daily round (UI_SHOP_DAILY_ROUND): one more step unlocked per day of the round, step rewards.</summary>
public sealed class DailyRoundShopService(GameTables data, ShopRewardService rewards, ContentProgressService progress)
{
    private const int MaxSteps = 7;

    public CsvRow? ActiveRound(long tabId)
    {
        var rounds = data.Table("UI_SHOP_DAILY_ROUND").Rows
            .Where(round => tabId == 0 || round.Int("TabId") == tabId)
            .ToList();

        return rounds.FirstOrDefault(IsRunning) ?? rounds.LastOrDefault();
    }

    private static bool IsRunning(CsvRow round)
    {
        var now = UnixTime.Now;

        return ShopService.ParseTime(round["StartTime"]) <= now && now < ShopService.ParseTime(round["EndTime"]);
    }

    /// <summary>Round state; each new day of the round unlocks one more step (max 7).</summary>
    public async Task<_character_shop_daily_round_info?> RoundInfoAsync(long characterId, CsvRow round)
    {
        var state = await progress.GetAsync(characterId, ContentKinds.DailyRound, round.Int("RoundId"));
        var now = UnixTime.Now;

        var countableToday = !ContentProgressService.SameDay(state.Time, now);
        if (countableToday && state.Value2 < MaxSteps)
        {
            state.Value2++;
            state.Time = now;
            ContentProgressService.Touch(state);
            countableToday = false;
        }

        return new _character_shop_daily_round_info
        {
            TabId = (uint)round.Int("TabId"),
            RoundId = (uint)round.Int("RoundId"),
            AvailableStep = (uint)state.Value2,
            CurrentStep = (uint)state.Value,
            IsRoundActive = IsRunning(round),
            IsCountableToday = countableToday,
        };
    }

    public async Task<(int Result, RewardBag Bag, _character_shop_daily_round_info? Info)> ClaimRoundAsync(
        long characterId,
        long tabId)
    {
        var bag = new RewardBag();

        var round = ActiveRound(tabId);
        if (round is null)
        {
            return ((int)PacketError.ShopNotBuyId, bag, null);
        }

        var info = await RoundInfoAsync(characterId, round);
        var state = await progress.GetAsync(characterId, ContentKinds.DailyRound, round.Int("RoundId"));
        if (state.Value >= state.Value2 || state.Value >= MaxSteps)
        {
            return ((int)PacketError.ShopLimitBuyCount, bag, info);
        }

        var step = state.Value + 1;
        await rewards.GrantAsync(
            characterId,
            round.Long($"Step{step}RewardId"),
            round.Long($"Step{step}RewardCount"),
            bag,
            round.Int($"Step{step}RewardType"));

        state.Value = step;
        ContentProgressService.Touch(state);
        await rewards.SaveAsync();

        info!.CurrentStep = (uint)state.Value;

        return (0, bag, info);
    }
}
