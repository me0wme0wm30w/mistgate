using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Quests;
using Mistgate.Game.Rewards;
using Mistgate.Game.Time;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// A member's guild cooperative missions. A member takes a mission from the guild board (CLIENT_GAME_ACCEPT_SUBQUEST
/// -> GAME_CLIENT_ADD_QUEST_COOPERATION), holds at most GuildCoopMission_MissionAcceptLimitCount at once, may give it up,
/// and turns it in once its count is reached (CLIENT_GAME_COMMIT_SUBQUEST -> GAME_CLIENT_ENDQUEST_COOPERATION): the
/// mission's money and item rewards go to the member, its coop points to the guild. A member needs
/// GuildCoopMission_DefaultTimeLimit hours in the guild first and clears at most
/// GuildCoopMission_DailyMissionCompleteLimitCount missions per day; daily and weekly clear counts restart at the
/// server's daily / weekly reset.
/// </summary>
public sealed class GuildCoopQuestService(
    GameDbContext db,
    GuildService guilds,
    GuildCoopMissionService coop,
    GuildCoopMissionRegistry registry,
    RewardService rewards,
    ResetClockRegistry clock)
{
    private DbSet<CharacterCoopMission> Missions => db.Set<CharacterCoopMission>();

    /// <summary>The quest index is a guild cooperative mission.</summary>
    public bool IsMission(int questIndex) => registry.IsMission(questIndex);

    /// <summary>Every mission row of the character, daily / weekly counts brought up to date.</summary>
    public async Task<List<CharacterCoopMission>> ListAsync(long characterId)
    {
        var rows = await Missions.Where(row => row.CharacterId == characterId).ToListAsync();

        var now = UnixTime.Now;
        foreach (var row in rows)
        {
            CoopClearCounters.Refresh(row, clock.LastDaily(now), clock.LastWeekly(now));
        }

        return rows;
    }

    /// <summary>Login view of one mission row.</summary>
    public static _cooperation_quest_info ToInfo(CharacterCoopMission mission)
    {
        return new _cooperation_quest_info
        {
            QuestIndex = mission.MissionId,
            State = (int)mission.State,
            ClearCount = mission.ClearCount,
            WeekClearCount = mission.WeekClearCount,
            UpdateTime = (uint)Math.Max(0, mission.UpdatedAt),
            PeriodClearCount = mission.PeriodClearCount,
        };
    }

    /// <summary>Take a mission from the guild board; null on success, else the reason it was refused.</summary>
    public async Task<PacketError?> AcceptAsync(long characterId, int missionId, int questType)
    {
        if (await guilds.MineAsync(characterId) is not (var guild, var member))
        {
            return PacketError.GuildNotMember;
        }

        var rows = await ListAsync(characterId);
        var refusal = await CheckAcceptAsync(guild.Id, member, missionId, rows);
        if (refusal is not null)
        {
            return refusal;
        }

        var row = rows.FirstOrDefault(mission => mission.MissionId == missionId);
        if (row is null)
        {
            row = new CharacterCoopMission { CharacterId = characterId, MissionId = missionId };
            Missions.Add(row);
        }

        row.GuildId = guild.Id;
        row.GroupId = registry.Mission(missionId)!.GroupId;
        row.State = QuestState.InProgress;
        row.Count = 0;
        row.QuestType = questType;
        row.UpdatedAt = UnixTime.Now;
        await db.SaveChangesAsync();

        return null;
    }

    /// <summary>Give up an open mission; its clear counts stay.</summary>
    public async Task<bool> CancelAsync(long characterId, int missionId)
    {
        var row = await Missions.FirstOrDefaultAsync(mission =>
            mission.CharacterId == characterId && mission.MissionId == missionId);
        if (row is null || !IsOpen(row))
        {
            return false;
        }

        row.State = QuestState.None;
        row.Count = 0;
        row.UpdatedAt = UnixTime.Now;
        await db.SaveChangesAsync();

        return true;
    }

    /// <summary>Turn in a finished mission: member rewards, coop points for the guild, the clear counted.</summary>
    public async Task<GAME_CLIENT_ENDQUEST_COOPERATION> TurnInAsync(long characterId, int missionId)
    {
        var reply = new GAME_CLIENT_ENDQUEST_COOPERATION { Index = missionId };
        var rows = await ListAsync(characterId);
        var row = rows.FirstOrDefault(mission => mission.MissionId == missionId);

        var refusal = await CheckTurnInAsync(characterId, row, rows);
        if (refusal is not null || row is null || registry.Mission(missionId) is not { } mission)
        {
            reply.Result = (int)(refusal ?? PacketError.WarpNotDoingQuest);
            reply.State = (int)(row?.State ?? QuestState.None);
            await db.SaveChangesAsync();
            return reply;
        }

        var bag = new RewardBag();
        foreach (var reward in mission.Rewards.Where(reward => !reward.IsCoopPoint))
        {
            await rewards.GrantAsync(characterId, reward.Id, reward.Count, bag, reward.Type);
        }

        row.State = QuestState.Completed;
        CoopClearCounters.AddClear(row, UnixTime.Now);
        await rewards.SaveAsync();

        reply.GuildPoint = (int)Math.Min(int.MaxValue, await coop.AddClearAsync(row.GuildId, characterId, mission));
        await db.Entry(row).ReloadAsync();

        reply.State = (int)row.State;
        reply.Clearcnt = row.ClearCount;
        reply.Weekclearcnt = row.WeekClearCount;
        reply.Periodclearcnt = row.PeriodClearCount;
        reply.CostInfos.AddRange(bag.CostInfos);
        reply.RewardItem.AddRange(bag.ItemViews);

        return reply;
    }

    private static bool IsOpen(CharacterCoopMission mission) =>
        mission.State is QuestState.InProgress or QuestState.Completable;

    private async Task<PacketError?> CheckAcceptAsync(
        long guildId,
        GuildMember member,
        int missionId,
        List<CharacterCoopMission> rows)
    {
        if (await coop.StateAsync(guildId) is not { } state)
        {
            return PacketError.GuildCoopMissionObjectErrorContentsLock;
        }

        if (JoinedTooRecently(member))
        {
            return PacketError.GuildCoopMissionMemberJoinTimeLimit;
        }

        if (registry.Mission(missionId) is not { } mission || mission.GroupId != state.GroupId)
        {
            return PacketError.NotMatchGuildCoopMissionGroupId;
        }

        if (!GuildCoopMissionService.Board(state).Contains(missionId))
        {
            return PacketError.NotMatchGuildCoopMissionId;
        }

        if (CoopClearCounters.Today(rows, clock.LastDaily(UnixTime.Now)) >= registry.DailyClearLimit)
        {
            return PacketError.GuildCoopMissionAllClearCount;
        }

        return rows.Count(IsOpen) >= registry.AcceptLimit ? PacketError.NotMatchGuildCoopMissionId : null;
    }

    /// <summary>
    /// A mission can be turned in once its count is reached, by a member of the guild it was taken for, while that guild
    /// is still on the mission's group and the member has clears left today. A mission left behind by a guild change or
    /// a finished group is dropped.
    /// </summary>
    private async Task<PacketError?> CheckTurnInAsync(
        long characterId,
        CharacterCoopMission? row,
        List<CharacterCoopMission> rows)
    {
        if (row is null || !IsOpen(row) || registry.Mission(row.MissionId) is not { } mission)
        {
            return PacketError.WarpNotDoingQuest;
        }

        var membership = await guilds.MineAsync(characterId);
        var state = membership is null ? null : await coop.StateAsync(membership.Value.Guild.Id);
        if (membership?.Guild.Id != row.GuildId || state is null || state.GroupId != row.GroupId)
        {
            row.State = QuestState.None;
            row.Count = 0;
            return PacketError.NotMatchGuildCoopMissionGroupId;
        }

        if (JoinedTooRecently(membership.Value.Member))
        {
            return PacketError.GuildCoopMissionMemberJoinTimeLimit;
        }

        if (row.Count < mission.Count)
        {
            return PacketError.QuestdailyNotClear;
        }

        var clearsToday = CoopClearCounters.Today(rows, clock.LastDaily(UnixTime.Now));

        return clearsToday >= registry.DailyClearLimit ? PacketError.GuildCoopMissionAllClearCount : null;
    }

    private bool JoinedTooRecently(GuildMember member) =>
        member.JoinedAt.AddHours(registry.JoinWaitHours) > DateTime.UtcNow;
}
