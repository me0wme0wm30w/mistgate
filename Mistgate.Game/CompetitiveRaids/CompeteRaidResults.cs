using Mistgate.Protocol;

namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// The result of a Competitive Raid as one raider sees it (_compete_result_common_info): the rewards everyone gets
/// (RewardExp, RewardCost01/02), whether its team won, its own PvP defeats, the MVP, and every raider who saw the end
/// with its PvP defeats and its result drops, most defeats first. Build it under the raid's lock.
/// </summary>
public static class CompeteRaidResults
{
    public static _compete_result_common_info For(CompeteRaid raid, long characterId, long endTime)
    {
        var def = raid.Def;
        var firstCost = def.RewardCosts.ElementAtOrDefault(0);
        var secondCost = def.RewardCosts.ElementAtOrDefault(1);
        var raider = raid.Find(characterId);
        var mvp = raid.Find(raid.MvpId);

        var info = new _compete_result_common_info
        {
            RewardExp = (uint)Math.Min(uint.MaxValue, def.RewardExp),
            RewardCostType1 = (uint)firstCost.CostId,
            RewardCostValue1 = (uint)firstCost.Count,
            RewardCostType2 = (uint)secondCost.CostId,
            RewardCostValue2 = (uint)secondCost.Count,
            EndTime = (uint)Math.Max(0, endTime),
            IsWin = raid.Winner != 0 && raider?.Team == raid.Winner,
            KillCount = (uint)(raider?.PvpKills ?? 0),
            MvpNickname = mvp?.Name ?? "",
            MvpClassId = (uint)(mvp?.ClassId ?? 0),
        };

        var board = raid.Raiders
            .Where(member => member.Rewarded)
            .OrderByDescending(member => member.PvpKills)
            .ThenBy(member => member.CharacterId)
            .Select(Line);
        info.UserRewardInfoList.AddRange(board);

        return info;
    }

    private static _compete_user_reward_info Line(CompeteRaider raider)
    {
        var line = new _user_raid_reward_info
        {
            UserUid = (ulong)raider.CharacterId,
            Nickname = raider.Name,
            ClassId = (uint)raider.ClassId,
            Level = (uint)raider.Level,
        };
        line.DefaultRewardInfo.AddRange(raider.Drops.Select(drop => new _raid_reward_info
        {
            ItemIndex = drop.ItemId,
            Count = drop.Count,
        }));

        return new _compete_user_reward_info { UserRewardInfo = line, PvpCount = (uint)raider.PvpKills };
    }
}
