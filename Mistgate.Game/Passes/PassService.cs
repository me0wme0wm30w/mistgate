using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.Game.Shops;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Passes;

/// <summary>
/// Battle passes, event passes and premium (daily) passes. Weekly missions earn points; rewards unlock by points and by
/// the paid tier owned (tier 1 is free, tiers 2 and 3 need the first or second paid pass).
/// Paid passes are free on this server: activation just sets the flag.
/// </summary>
public sealed class PassService(GameTables data, RewardService rewards, ContentProgressService progress)
{
    private readonly PremiumPassBook premium = new(data, rewards, progress);

    public const int EventPassGroupType = 101, PremiumGroupType = 201;

    public static PassKinds Battle => PassKinds.Battle;

    public static PassKinds Event => PassKinds.Event;

    public static long Time(string text) => ShopService.ParseTime(text);

    public CsvRow? Info(long id) => data.Table("BATTLE_PASS_INFO").Find("Id", id);

    public static bool IsEvent(CsvRow info) => info.Int("GroupType") == EventPassGroupType;

    public static bool IsPremium(CsvRow info) => info.Int("GroupType") == PremiumGroupType;

    /// <summary>Passes running now (event passes when <paramref name="eventPass"/>, battle passes otherwise).</summary>
    public List<CsvRow> Active(bool eventPass)
    {
        var now = UnixTime.Now;

        return data.Table("BATTLE_PASS_INFO").Rows
            .Where(row => !IsPremium(row) && IsEvent(row) == eventPass && IsRunning(row, now))
            .ToList();
    }

    /// <summary>Current week (Order) of a pass and its mission group.</summary>
    public (int Order, int MissionGroupId, long Start, long End) Week(CsvRow info)
    {
        var now = UnixTime.Now;
        var weeks = data.Table("BATTLE_PASS_GROUP")
            .Where("GroupId", info.Long("BattlePassGroupId"))
            .OrderBy(week => week.Int("Order"))
            .ToList();

        var current = weeks.LastOrDefault(week => Time(week["WeekOpenTime"]) <= now) ?? weeks.FirstOrDefault();
        if (current is null)
        {
            return (1, 0, Time(info["MissionStart"]), Time(info["MissionEnd"]));
        }

        var next = weeks.FirstOrDefault(week => week.Int("Order") == current.Int("Order") + 1);
        var start = Time(current["WeekOpenTime"]);
        var end = next is null ? Time(info["MissionEnd"]) : Time(next["WeekOpenTime"]);

        return (current.Int("Order"), current.Int("MissionGroupId"), start, end);
    }

    /// <summary>Pass owning a mission (via its weekly mission group).</summary>
    public CsvRow? InfoForMission(CsvRow mission, bool eventPass)
    {
        var group = data.Table("BATTLE_PASS_GROUP").Rows
            .FirstOrDefault(week => week.Int("MissionGroupId") == mission.Int("GroupId"));

        if (group is null)
        {
            return Active(eventPass).FirstOrDefault();
        }

        return data.Table("BATTLE_PASS_INFO").Rows
            .FirstOrDefault(info => info.Int("BattlePassGroupId") == group.Int("GroupId"));
    }

    public async Task<long> FlagsAsync(long characterId, PassKinds kind, long infoId)
    {
        var pass = await progress.FindAsync(characterId, kind.Pass, infoId);

        return pass?.Value ?? 0;
    }

    public async Task<long> PointsAsync(long characterId, PassKinds kind, long infoId)
    {
        var cleared = (await progress.ListAsync(characterId, kind.Mission)).Where(mission => mission.Value2 == infoId);
        var missions = data.Table("BATTLE_PASS_MISSION");

        return cleared.Sum(mission => missions.Find("Id", mission.Key)?.Long("MissionPoint") ?? 0);
    }

    public async Task<List<_character_battle_pass_date>> BattleDatesAsync(long characterId)
    {
        var dates = new List<_character_battle_pass_date>();

        foreach (var info in Active(false))
        {
            var flags = await FlagsAsync(characterId, Battle, info.Int("Id"));
            var week = Week(info);

            dates.Add(new _character_battle_pass_date
            {
                BattlePassInfoUid = (ulong)info.Int("Id"),
                CharacterBattlePass = (ulong)(flags & 1),
                CharacterBattlePass2 = (ulong)((flags >> 1) & 1),
                Order = week.Order,
                MissionStartTime = (ulong)week.Start,
                MissionEndTime = (ulong)week.End,
            });
        }

        return dates;
    }

    public async Task<List<_character_event_pass_date>> EventDatesAsync(long characterId)
    {
        var dates = new List<_character_event_pass_date>();

        foreach (var info in Active(true))
        {
            var flags = await FlagsAsync(characterId, Event, info.Int("Id"));

            dates.Add(new _character_event_pass_date
            {
                EventPassUserEventId = info.Int("Id"),
                CharacterEventPass = (ulong)(flags & 1),
                CharacterEventPass2 = (ulong)((flags >> 1) & 1),
                EventPassStartTime = (ulong)Time(info["MissionStart"]),
                EventPassEndTime = (ulong)Time(info["MissionEnd"]),
            });
        }

        return dates;
    }

    /// <summary>
    /// Activate paid pass <paramref name="number"/> (1 or 2). Pays the ticket item when the character owns it; otherwise free.
    /// </summary>
    public async Task<(int Result, RewardBag Bag)> BuyAsync(
        long characterId,
        PassKinds kind,
        long infoId,
        int number,
        bool useTicket)
    {
        var bag = new RewardBag();

        var info = Info(infoId);
        if (info is null || number is < 1 or > 2)
        {
            return ((int)PacketError.BattlePassNotExistProductId, bag);
        }

        var pass = await progress.GetAsync(characterId, kind.Pass, infoId);
        var bit = 1L << (number - 1);
        if ((pass.Value & bit) != 0)
        {
            return ((int)PacketError.BattlePassAlredyExist, bag);
        }

        if (useTicket)
        {
            await SpendTicketIfOwnedAsync(characterId, info, number, bag);
        }

        pass.Value |= bit;
        pass.Time = UnixTime.Now;
        ContentProgressService.Touch(pass);
        await rewards.SaveAsync();

        return (0, bag);
    }

    /// <summary>Clear missions (direct = pay the immediate-complete cost). Returns the pass the missions belong to.</summary>
    public async Task<(int Result, RewardBag Bag, CsvRow? Info)> ClearAsync(
        long characterId,
        PassKinds kind,
        IEnumerable<uint> missionIds,
        bool direct,
        bool eventPass)
    {
        var bag = new RewardBag();
        var missions = data.Table("BATTLE_PASS_MISSION");
        CsvRow? info = null;

        foreach (var id in missionIds)
        {
            var mission = missions.Find("Id", id);
            if (mission is null)
            {
                return ((int)PacketError.BattlePassCompleteInfoNotMatch, bag, info);
            }

            info ??= InfoForMission(mission, eventPass);

            var missionProgress = await progress.GetAsync(characterId, kind.Mission, id);
            if (missionProgress.Value > 0)
            {
                continue;
            }

            var payImmediately = direct && mission.Int("ImmediateType") > 0;
            if (payImmediately
                && !await rewards.SpendAsync(characterId, mission.Long("ImmediateId"), mission.Long("Value"), bag))
            {
                return ((int)PacketError.BattlePassNotEnoughImmediateValue, bag, info);
            }

            missionProgress.Value = 1;
            missionProgress.Value2 = InfoForMission(mission, eventPass)?.Int("Id") ?? 0;
            missionProgress.Time = UnixTime.Now;
            ContentProgressService.Touch(missionProgress);
        }

        await rewards.SaveAsync();

        return (0, bag, info ?? Active(eventPass).FirstOrDefault());
    }

    public async Task<List<ContentProgress>> ClearedAsync(long characterId, PassKinds kind)
    {
        var missions = await progress.ListAsync(characterId, kind.Mission);

        return missions.Where(mission => mission.Value > 0).ToList();
    }

    public async Task<List<ContentProgress>> ClaimedAsync(long characterId, PassKinds kind)
    {
        var claimed = await progress.ListAsync(characterId, kind.Reward);

        return claimed.Where(reward => reward.Value > 0).ToList();
    }

    public static int Tier(CsvRow reward) => int.TryParse(reward["RewardGroup"][..1], out var tier) ? tier : 1;

    /// <summary>Claim rewards: point threshold reached, paid tier owned, not yet claimed.</summary>
    public async Task<(int Result, RewardBag Bag)> RewardAsync(long characterId, PassKinds kind, IEnumerable<uint> rewardIds)
    {
        var bag = new RewardBag();
        var table = data.Table("BATTLE_PASS_REWARD");
        var classId = await rewards.ClassIdAsync(characterId);
        var result = 0;

        foreach (var id in rewardIds)
        {
            var reward = table.Find("Id", id);
            if (reward is null)
            {
                result = (int)PacketError.BattlePassCompleteInfoNotMatch;
                continue;
            }

            var info = data.Table("BATTLE_PASS_INFO").Rows
                .FirstOrDefault(pass => pass.Long("BattlePassRewardGroupId") == reward.Long("GroupId"));
            var infoId = info?.Int("Id") ?? 0;

            var claim = await progress.GetAsync(characterId, kind.Reward, id);
            var error = await RewardErrorAsync(characterId, kind, reward, infoId, claim);
            if (error != 0)
            {
                result = error;
                continue;
            }

            await PassRewardGrant.GrantForClassAsync(rewards, characterId, classId, reward, bag);

            claim.Value = 1;
            claim.Value2 = infoId;
            claim.Time = UnixTime.Now;
            ContentProgressService.Touch(claim);
        }

        await rewards.SaveAsync();

        return (result, bag);
    }

    public List<CsvRow> PremiumInfos()
    {
        var now = UnixTime.Now;

        return data.Table("BATTLE_PASS_INFO").Rows
            .Where(row => IsPremium(row) && IsRunning(row, now))
            .ToList();
    }

    public CsvRow? PremiumDef(long premiumPassId) => premium.Definition(premiumPassId);

    public Task<_battle_pass_info> PremiumViewAsync(long characterId, CsvRow info) =>
        premium.ViewAsync(characterId, info);

    /// <summary>Activate a premium pass (free) with its first buff.</summary>
    public Task<(int Result, ContentProgress? Pass)> ActivatePremiumAsync(long characterId, long premiumPassId, int buffId) =>
        premium.ActivateAsync(characterId, premiumPassId, buffId);

    public Task<(int Result, RewardBag Bag)> ChangePremiumBuffAsync(long characterId, long premiumPassId, int buffId) =>
        premium.ChangeBuffAsync(characterId, premiumPassId, buffId);

    /// <summary>Daily step reward of a premium pass; immediate = catch up a future step by paying its Immediate cost.</summary>
    public Task<(int Result, RewardBag Bag)> PremiumRewardAsync(
        long characterId,
        CsvRow info,
        long premiumPassId,
        int step,
        bool immediate) =>
        premium.RewardAsync(characterId, info, premiumPassId, step, immediate);

    private static bool IsRunning(CsvRow info, long now) =>
        Time(info["MissionStart"]) <= now && now < Time(info["MissionEnd"]);

    private async Task SpendTicketIfOwnedAsync(long characterId, CsvRow info, int number, RewardBag bag)
    {
        var ticket = info.Long($"TicketId{number}");
        var count = Math.Max(1, info.Long($"TicketIdCount{number}"));

        if (ticket > 0 && await rewards.BalanceAsync(characterId, ticket) >= count)
        {
            await rewards.SpendAsync(characterId, ticket, count, bag);
        }
    }

    /// <summary>Why a pass reward cannot be claimed, or 0 when it can.</summary>
    private async Task<int> RewardErrorAsync(long characterId, PassKinds kind, CsvRow reward, long infoId, ContentProgress claim)
    {
        if (claim.Value > 0)
        {
            return (int)PacketError.BattlePassAlreadyReward;
        }

        var tier = Tier(reward);
        if (tier > 1)
        {
            var flags = await FlagsAsync(characterId, kind, infoId);
            if ((flags & (1L << (tier - 2))) == 0)
            {
                return (int)PacketError.BattlePassNotExistTicket;
            }
        }

        if (await PointsAsync(characterId, kind, infoId) < reward.Long("NeedPoint"))
        {
            return (int)PacketError.BattlePassNotEnoughMissionPoint;
        }

        return 0;
    }
}
