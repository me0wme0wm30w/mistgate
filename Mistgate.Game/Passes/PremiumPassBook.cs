using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Passes;

/// <summary>
/// Premium (daily) passes: activated for a number of days with a chosen buff, they pay one step reward per day.
/// A step already claimed today can be caught up early by paying its immediate cost.
/// </summary>
internal sealed class PremiumPassBook(GameTables data, RewardService rewards, ContentProgressService progress)
{
    private const long SecondsPerDay = 86400L;

    public CsvRow? Definition(long premiumPassId) => data.Table("BATTLE_PASS_PREMIUM").Find("Id", premiumPassId);

    public async Task<_battle_pass_info> ViewAsync(long characterId, CsvRow info)
    {
        var now = UnixTime.Now;
        var view = new _battle_pass_info
        {
            EventId = info.Int("Id"),
            BattlePassId = info.Int("Id"),
            EventStartTime = (ulong)PassService.Time(info["MissionStart"]),
            EventEndTime = (ulong)PassService.Time(info["MissionEnd"]),
        };

        var premiumPassIds = new[] { info.Long("PremiumPassId1"), info.Long("PremiumPassId2") }.Where(id => id > 0);

        foreach (var premiumPassId in premiumPassIds)
        {
            var pass = await progress.FindAsync(characterId, ContentKinds.PremiumPass, premiumPassId);
            var lastRewardTime = pass is null ? 0 : LastRewardTime(pass);

            view.PremiumPassInfoList.Add(new _premium_pass_info
            {
                IsPremiumPassActivated = pass is not null && pass.Time > now,
                PremiumPassId = (int)premiumPassId,
                RewardStep = (int)(pass?.Value ?? 0),
                CurrentBuffId = (int)(pass?.Value2 ?? 0),
                IsTodayStep = ContentProgressService.SameDay(lastRewardTime, now),
                NextDailyRewardTime = (ulong)ContentProgressService.NextDay(now),
                BattlePassEndTime = (ulong)(pass?.Time ?? 0),
            });
        }

        return view;
    }

    public async Task<(int Result, ContentProgress? Pass)> ActivateAsync(long characterId, long premiumPassId, int buffId)
    {
        var definition = Definition(premiumPassId);
        if (definition is null)
        {
            return ((int)PacketError.BattlePassNotExistProductId, null);
        }

        var buffs = RewardService.Longs(definition, "BuffSelectList");
        if (buffId != 0 && buffs.Length > 0 && !buffs.Contains(buffId))
        {
            return ((int)PacketError.BattlePasspRemiumErrorInvalidBuffId, null);
        }

        var pass = await progress.GetAsync(characterId, ContentKinds.PremiumPass, premiumPassId);
        var now = UnixTime.Now;

        if (pass.Time <= now)
        {
            pass.Value = 0;
            pass.Data = "";
            pass.Time = now + Math.Max(1, definition.Int("ActiveDay")) * SecondsPerDay;
        }

        pass.Value2 = buffId != 0 ? buffId : buffs.FirstOrDefault();
        ContentProgressService.Touch(pass);
        await progress.SaveAsync();

        return (0, pass);
    }

    public async Task<(int Result, RewardBag Bag)> ChangeBuffAsync(long characterId, long premiumPassId, int buffId)
    {
        var bag = new RewardBag();

        var definition = Definition(premiumPassId);
        var pass = await progress.FindAsync(characterId, ContentKinds.PremiumPass, premiumPassId);
        if (definition is null || pass is null || pass.Time <= UnixTime.Now)
        {
            return ((int)PacketError.BattlePassNotExistTicket, bag);
        }

        if (!RewardService.Longs(definition, "BuffSelectList").Contains(buffId))
        {
            return ((int)PacketError.BattlePasspRemiumErrorInvalidBuffId, bag);
        }

        var paid = await rewards.SpendAsync(
            characterId,
            definition.Long("ChangeCostId"),
            definition.Long("ChangeCostCount"),
            bag);

        if (!paid)
        {
            return ((int)PacketError.CommonSmallCostValue, bag);
        }

        pass.Value2 = buffId;
        ContentProgressService.Touch(pass);
        await rewards.SaveAsync();

        return (0, bag);
    }

    public async Task<(int Result, RewardBag Bag)> RewardAsync(
        long characterId,
        CsvRow info,
        long premiumPassId,
        int step,
        bool immediate)
    {
        var bag = new RewardBag();
        var now = UnixTime.Now;

        var pass = await progress.FindAsync(characterId, ContentKinds.PremiumPass, premiumPassId);
        if (pass is null || pass.Time <= now)
        {
            return ((int)PacketError.BattlePassNotExistTicket, bag);
        }

        var nextStep = (int)pass.Value + 1;
        if (step != 0 && step != nextStep)
        {
            return ((int)PacketError.BattlePassCompleteInfoNotMatch, bag);
        }

        var tier = premiumPassId == info.Long("PremiumPassId2") ? 2 : 1;
        var reward = StepReward(info, nextStep, tier);
        if (reward is null)
        {
            return ((int)PacketError.BattlePassAlreadyReward, bag);
        }

        var claimedToday = ContentProgressService.SameDay(LastRewardTime(pass), now);
        if (claimedToday)
        {
            var error = await PayImmediateAsync(characterId, reward, immediate, bag);
            if (error != 0)
            {
                return (error, bag);
            }
        }

        var classId = await rewards.ClassIdAsync(characterId);
        await PassRewardGrant.GrantForClassAsync(rewards, characterId, classId, reward, bag);

        pass.Value = nextStep;
        if (!claimedToday)
        {
            pass.Data = now.ToString();
        }

        ContentProgressService.Touch(pass);
        await rewards.SaveAsync();

        return (0, bag);
    }

    /// <summary>Catching up a step early: refused unless asked for, and paid when the step has a cost. 0 = go ahead.</summary>
    private async Task<int> PayImmediateAsync(long characterId, CsvRow reward, bool immediate, RewardBag bag)
    {
        if (!immediate)
        {
            return (int)PacketError.BattlePassAlreadyReward;
        }

        if (reward.Int("ImmediateType") <= 0)
        {
            return 0;
        }

        var paid = await rewards.SpendAsync(characterId, reward.Long("ImmediateId"), reward.Long("ImmediateCount"), bag);

        return paid ? 0 : (int)PacketError.BattlePassNotEnoughImmediateValue;
    }

    private CsvRow? StepReward(CsvRow info, int step, int tier) =>
        data.Table("BATTLE_PASS_REWARD")
            .Where("GroupId", info.Long("BattlePassRewardGroupId"))
            .FirstOrDefault(reward => reward.Int("Number") == step && HasTier(reward, tier));

    private static bool HasTier(CsvRow reward, int tier) =>
        int.TryParse(reward["RewardGroup"][..1], out var rewardTier) && rewardTier == tier;

    private static long LastRewardTime(ContentProgress pass) => long.TryParse(pass.Data, out var time) ? time : 0;
}
