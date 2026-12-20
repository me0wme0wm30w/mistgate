using Mistgate.Domain.Content;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Characters;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Rewards;
using Mistgate.Game.Time;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds.DailyMissions;

/// <summary>
/// Guild daily missions (GUILD_DAILY_MISSION). Every guild member works on all of them at once: the same game events
/// that feed the cooperative missions (<see cref="GuildCoopProgressService"/>) count toward each daily mission they
/// match, up to Parameter1. Progress is one ContentProgress row per mission ("guild.daily": Value = count, Value2 =
/// state, Data = today's clears, Time = last change) that only counts for its UTC day; the daily reset drops it.
/// Turning in (CLIENT_GAME_ENDQUEST_GUILD_DAILY_ALL_MISSION) takes every finished mission at once, up to
/// Guild_Daily_Mission_MaxCnt clears a day each: the member gets the Personal rewards, the guild the Guild rewards
/// (type 1 guild money, type 5 guild exp), and the mission's count starts over. Changes are pushed as
/// GAME_CLIENT_GUILD_DAILY_MISSION_DATA.
/// </summary>
public sealed class GuildDailyMissionService(
    ContentProgressService progress,
    GuildService guilds,
    RewardService rewards,
    GuildDailyMissionRegistry registry)
{
    public const int StateOpen = 0;

    /// <summary>The count is reached; the mission waits to be turned in.</summary>
    public const int StateCompletable = 1;

    /// <summary>Today's clears are used up.</summary>
    public const int StateDone = 2;

    private static string Kind => ResetService.GuildDailyKind;

    /// <summary>Today's progress of the character's daily missions.</summary>
    public async Task<GAME_CLIENT_GUILD_DAILY_MISSION_DATA> TodayAsync(long characterId)
    {
        var now = UnixTime.Now;
        var rows = await progress.ListAsync(characterId, Kind);

        var reply = new GAME_CLIENT_GUILD_DAILY_MISSION_DATA();
        reply.GuildDailyMissionInfos.AddRange(rows
            .Where(row => ContentProgressService.SameDay(row.Time, now))
            .Select(row => new _guild_daily_mission_info
            {
                Index = (int)row.Key,
                Count = (int)row.Value,
                State = (int)row.Value2,
            }));

        return reply;
    }

    /// <summary>Add one to every daily mission one of the events counts for (guild members only).</summary>
    public async Task AdvanceAsync(long characterId, IReadOnlyCollection<CoopMissionEvent> events)
    {
        var counted = registry.Missions.Where(mission => events.Any(mission.Matches)).ToList();
        if (counted.Count == 0 || await guilds.MemberAsync(characterId) is null)
        {
            return;
        }

        var now = UnixTime.Now;
        var changed = false;

        foreach (var mission in counted)
        {
            var row = Today(await progress.GetAsync(characterId, Kind, mission.MissionId), now);
            if (row.Value2 != StateOpen)
            {
                continue;
            }

            row.Value = Math.Min(mission.Count, row.Value + 1);
            row.Value2 = row.Value >= mission.Count ? StateCompletable : StateOpen;
            row.Time = now;
            ContentProgressService.Touch(row);
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        await progress.SaveAsync();
        await guilds.SendAsync(characterId, PacketType.GameClientGuildDailyMissionData, await TodayAsync(characterId));
    }

    /// <summary>Turn in every finished daily mission of today.</summary>
    public async Task<GAME_CLIENT_ENDQUEST_GUILD_DAILY_ALL_MISSION> TurnInAllAsync(long characterId)
    {
        var reply = new GAME_CLIENT_ENDQUEST_GUILD_DAILY_ALL_MISSION();
        if (await guilds.MineAsync(characterId) is not (var guild, _))
        {
            reply.Result = (int)PacketError.GuildNotMember;
            return reply;
        }

        var now = UnixTime.Now;
        var bag = new RewardBag();

        foreach (var row in await progress.ListAsync(characterId, Kind))
        {
            if (registry.Mission((int)row.Key) is not { } mission || !CanTurnIn(row, mission, now))
            {
                continue;
            }

            var clears = Clears(row) + 1;
            await GrantAsync(characterId, guild, mission, bag);

            row.Data = clears.ToString();
            row.Value = 0;
            row.Value2 = clears >= mission.MaxClears ? StateDone : StateOpen;
            row.Time = now;
            ContentProgressService.Touch(row);

            reply.Indexs.Add(mission.MissionId);
            reply.States.Add((int)row.Value2);
            reply.Clearcnts.Add(clears);
        }

        await rewards.SaveAsync();
        await guilds.SaveAsync();

        reply.CostInfos.AddRange(bag.CostInfos);
        reply.RewardItem.AddRange(bag.ItemViews);

        return reply;
    }

    /// <summary>A row from an earlier day starts over.</summary>
    private static ContentProgress Today(ContentProgress row, long now)
    {
        if (row.Time != 0 && !ContentProgressService.SameDay(row.Time, now))
        {
            row.Value = 0;
            row.Value2 = StateOpen;
            row.Data = "";
        }

        return row;
    }

    private static int Clears(ContentProgress row) => int.TryParse(row.Data, out var clears) ? clears : 0;

    private static bool CanTurnIn(ContentProgress row, GuildDailyMissionDef mission, long now)
    {
        if (!ContentProgressService.SameDay(row.Time, now) || row.Value2 == StateDone)
        {
            return false;
        }

        return row.Value >= mission.Count && Clears(row) < mission.MaxClears;
    }

    private async Task GrantAsync(long characterId, Guild guild, GuildDailyMissionDef mission, RewardBag bag)
    {
        foreach (var reward in mission.PersonalRewards)
        {
            await rewards.GrantAsync(characterId, reward.Id, reward.Count, bag, reward.Type);
        }

        foreach (var reward in mission.GuildRewards)
        {
            if (reward.Type == GuildDailyMissionDef.GuildRewardMoney)
            {
                await guilds.AddCurrencyAsync(guild.Id, reward.Id, reward.Count);
            }
            else if (reward.Type == GuildDailyMissionDef.GuildRewardExp)
            {
                await guilds.AddExpAsync(guild, reward.Count);
            }
        }
    }
}
