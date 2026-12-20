using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Quests;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// A guild's cooperative mission period. Once the guild's coop development node reaches GuildCoopMission_DevLevel it
/// draws a mission group for that node's level (GUILD_COOP_MISSION_GROUP_LIST by GroupRate) and a board of that
/// group's missions (Mission_Difficulty_Easy / Normal / Hard of each difficulty). Every mission a member clears brings
/// its coop points to the guild and to the member's contribution, and is replaced on the board by another mission of
/// the same difficulty. When the points reach the group's NeedCoopPoint the group is complete: it earns one coop boss
/// summon, and a new group, board and contribution period start. Every change is announced to the online members
/// with WORLD_CLIENT_GUILD_COOP_MISSION_CHANGED_MISSION; they then ask for the list again.
/// </summary>
public sealed class GuildCoopMissionService(
    GameDbContext db,
    GuildService guilds,
    GuildCoopMissionRegistry registry)
{
    private DbSet<GuildCoopMission> States => db.Set<GuildCoopMission>();

    private DbSet<GuildCoopGroupClear> Clears => db.Set<GuildCoopGroupClear>();

    private DbSet<GuildCoopContribution> Contributions => db.Set<GuildCoopContribution>();

    /// <summary>Missions on a board, in board order.</summary>
    public static IReadOnlyList<int> Board(GuildCoopMission state)
    {
        return state.MissionIds
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part, out var missionId) ? missionId : 0)
            .Where(missionId => missionId > 0)
            .ToList();
    }

    /// <summary>
    /// The guild's current period (read only), started on first use once the content is open; null while the guild's
    /// coop development level is below GuildCoopMission_DevLevel.
    /// </summary>
    public async Task<GuildCoopMission?> StateAsync(long guildId)
    {
        var state = await States.AsNoTracking().FirstOrDefaultAsync(row => row.GuildId == guildId);
        if (state is not null)
        {
            return state;
        }

        var developLevel = await DevelopLevelAsync(guildId);
        if (developLevel < registry.DevelopLevel)
        {
            return null;
        }

        var groupId = registry.PickGroup(developLevel, Random.Shared);
        if (groupId == 0)
        {
            return null;
        }

        var started = NewPeriod(guildId, groupId);
        States.Add(started);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Another request started the period first: use that one.
            db.Entry(started).State = EntityState.Detached;
            return await States.AsNoTracking().FirstOrDefaultAsync(row => row.GuildId == guildId);
        }

        db.Entry(started).State = EntityState.Detached;

        return started;
    }

    /// <summary>WORLD_CLIENT_GUILD_COOP_MISSION_LIST: current group, points, board and the completed groups.</summary>
    public async Task<WORLD_CLIENT_GUILD_COOP_MISSION_LIST> ListAsync(long guildId)
    {
        var reply = new WORLD_CLIENT_GUILD_COOP_MISSION_LIST { GuildUid = (ulong)guildId };
        if (guildId == 0 || await StateAsync(guildId) is not { } state)
        {
            return reply;
        }

        reply.CurrentGroupIdx = state.GroupId;
        reply.CurrentMissionPoint = (ulong)Math.Max(0, state.Point);
        reply.CurrnetGuildMissionList.AddRange(Board(state)
            .Select(missionId => new _current_guild_mission_list { MissionIdx = missionId }));

        var clears = await Clears.AsNoTracking()
            .Where(clear => clear.GuildId == guildId)
            .OrderBy(clear => clear.GroupId)
            .ToListAsync();
        reply.CompleteGuildMissionGroupList.AddRange(clears.Select(clear => new _complete_guild_mission_group_list
        {
            GroupIdx = clear.GroupId,
            SummonCount = clear.SummonCount,
        }));

        return reply;
    }

    /// <summary>WORLD_CLIENT_GUILD_COOP_MISSION_MEMBER_POPUP: every member with the coop points of the current period.</summary>
    public async Task<WORLD_CLIENT_GUILD_COOP_MISSION_MEMBER_POPUP> MemberPopupAsync(long guildId)
    {
        var reply = new WORLD_CLIENT_GUILD_COOP_MISSION_MEMBER_POPUP { GuildUid = (ulong)guildId };

        var members = await guilds.MembersAsync(guildId);
        var characters = await guilds.CharactersAsync(members.Select(member => member.CharacterId));
        var points = await Contributions.AsNoTracking()
            .Where(contribution => contribution.GuildId == guildId)
            .ToDictionaryAsync(contribution => contribution.CharacterId, contribution => contribution.Point);

        foreach (var member in members)
        {
            if (!characters.TryGetValue(member.CharacterId, out var character))
            {
                continue;
            }

            reply.GuildMemberList.Add(new _guild_member_current_mission_info
            {
                UserUid = (ulong)character.Id,
                MemberName = character.Name,
                MemeberLevel = (uint)character.Level,
                ClassId = (uint)character.ClassId,
                CombatPoint = character.CombatPoint,
                MissionPoint = (ulong)Math.Max(0, points.GetValueOrDefault(character.Id)),
            });
        }

        return reply;
    }

    /// <summary>
    /// A member cleared <paramref name="mission"/>: its coop points go to the guild and the member, the mission is
    /// replaced on the board and the group completes when the points reach NeedCoopPoint. Returns the guild's points
    /// after the clear.
    /// </summary>
    public async Task<long> AddClearAsync(long guildId, long characterId, CoopMissionDef mission)
    {
        if (await StateAsync(guildId) is not { } state || state.GroupId != mission.GroupId)
        {
            return 0;
        }

        await ReplaceOnBoardAsync(state, mission.MissionId);

        var points = mission.CoopPoint;
        if (points > 0)
        {
            await AddContributionAsync(guildId, characterId, points);
            await States
                .Where(row => row.GuildId == guildId && row.GroupId == state.GroupId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Point, row => row.Point + points));
        }

        var current = await States.AsNoTracking().FirstAsync(row => row.GuildId == guildId);
        if (registry.Group(current.GroupId) is { NeedPoint: > 0 } group && current.Point >= group.NeedPoint)
        {
            await CompleteGroupAsync(current, group.NeedPoint);
            current = await States.AsNoTracking().FirstAsync(row => row.GuildId == guildId);
        }

        await NotifyChangedAsync(guildId);

        return current.Point;
    }

    /// <summary>Tell every online member that the guild's missions changed (they ask for the list again).</summary>
    public Task NotifyChangedAsync(long guildId)
    {
        var notice = new WORLD_CLIENT_GUILD_COOP_MISSION_CHANGED_MISSION { GuildUid = (ulong)guildId };

        return guilds.BroadcastAsync(guildId, PacketType.WorldClientGuildCoopMissionChangedMission, notice);
    }

    private async Task<int> DevelopLevelAsync(long guildId)
    {
        var node = await db.Set<GuildDevelop>()
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.GuildId == guildId && row.DevId == registry.DevelopId);

        return node?.Level ?? 0;
    }

    private GuildCoopMission NewPeriod(long guildId, int groupId)
    {
        return new GuildCoopMission
        {
            GuildId = guildId,
            GroupId = groupId,
            MissionIds = string.Join(',', registry.RollBoard(groupId, Random.Shared)),
            StartedAt = UnixTime.Now,
        };
    }

    /// <summary>The cleared mission makes room for another of its difficulty (only if the board still holds it).</summary>
    private async Task ReplaceOnBoardAsync(GuildCoopMission state, int missionId)
    {
        var board = Board(state).ToList();
        var slot = board.IndexOf(missionId);
        if (slot < 0 || registry.Replacement(missionId, board, Random.Shared) is not { } replacement)
        {
            return;
        }

        board[slot] = replacement;
        var updated = string.Join(',', board);

        await States
            .Where(row => row.GuildId == state.GuildId && row.MissionIds == state.MissionIds)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.MissionIds, updated));
    }

    private async Task AddContributionAsync(long guildId, long characterId, long points)
    {
        var contribution = await Contributions.FirstOrDefaultAsync(row =>
            row.GuildId == guildId && row.CharacterId == characterId);
        if (contribution is null)
        {
            contribution = new GuildCoopContribution { GuildId = guildId, CharacterId = characterId };
            Contributions.Add(contribution);
        }

        contribution.Point += points;
        await db.SaveChangesAsync();
        db.Entry(contribution).State = EntityState.Detached;
    }

    /// <summary>
    /// The group is done: one more coop boss summon for it, then a new group (drawn for the current development
    /// level), board and contribution period. Only the first caller to see the full points moves the guild on.
    /// </summary>
    private async Task CompleteGroupAsync(GuildCoopMission state, long needPoint)
    {
        var developLevel = Math.Max(registry.DevelopLevel, await DevelopLevelAsync(state.GuildId));
        var next = NewPeriod(state.GuildId, registry.PickGroup(developLevel, Random.Shared));
        if (next.GroupId == 0)
        {
            next.GroupId = state.GroupId;
            next.MissionIds = string.Join(',', registry.RollBoard(state.GroupId, Random.Shared));
        }

        var moved = await States
            .Where(row => row.GuildId == state.GuildId && row.GroupId == state.GroupId && row.Point >= needPoint)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.GroupId, next.GroupId)
                .SetProperty(row => row.Point, 0L)
                .SetProperty(row => row.MissionIds, next.MissionIds)
                .SetProperty(row => row.StartedAt, next.StartedAt));
        if (moved == 0)
        {
            return;
        }

        var clear = await Clears.FirstOrDefaultAsync(row => row.GuildId == state.GuildId && row.GroupId == state.GroupId);
        if (clear is null)
        {
            clear = new GuildCoopGroupClear { GuildId = state.GuildId, GroupId = state.GroupId };
            Clears.Add(clear);
        }

        clear.SummonCount++;
        await db.SaveChangesAsync();

        await Contributions.Where(row => row.GuildId == state.GuildId).ExecuteDeleteAsync();
        await db.Set<CharacterCoopMission>()
            .Where(row => row.GuildId == state.GuildId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.PeriodClearCount, 0));
    }
}
