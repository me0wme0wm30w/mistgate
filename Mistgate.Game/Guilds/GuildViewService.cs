using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>
/// Wire views of guilds and members (guild info, ranking rows, member rows, join requests, history) built from
/// <see cref="GuildService"/>.
/// </summary>
public sealed class GuildViewService(GuildService guilds, GameDbContext db)
{
    private const int DefaultGiftKeyMaintainSeconds = 86400;
    private const int MemberGradeCount = 4;

    public _guild_gift_box_info GiftBox(Guild guild)
    {
        return new _guild_gift_box_info
        {
            GuildGiftLevel = (uint)guild.GiftLevel,
            GuildGiftExp = (uint)guild.GiftExp,
            GuildGiftBoxKey = (uint)guild.GiftBoxKey,
            GuildGiftBoxKeyMaintainTime =
                (uint)guilds.Info("GUILD_Gift_Golden_Key_Maintain_Time", DefaultGiftKeyMaintainSeconds),
        };
    }

    public async Task<_guild_info> InfoAsync(Guild guild)
    {
        return new _guild_info
        {
            GuildUid = (ulong)guild.Id,
            GuildName = guild.Name,
            MasterName = guild.MasterName,
            GuildMark = (uint)guild.Mark,
            GuildMarkEdge = (uint)guild.MarkEdge,
            GuildJoinType = (uint)guild.JoinType,
            GuildLevel = (uint)guild.Level,
            GuildMembers = (uint)await guilds.MemberCountAsync(guild.Id),
            GuildMaxMembers = (uint)guilds.MaxMembers(guild.Level),
            GuildPr = guild.Pr,
            GuildNotice = guild.Notice,
            MasterUid = (ulong)guild.MasterId,
            GuildRank = (uint)await guilds.RankAsync(guild),
            TotalCombatPoint = await guilds.TotalCombatPointAsync(guild.Id),
            JoinLimitCombatPoint = guild.JoinLimitCombatPoint,
            GuildGiftBoxInfo = GiftBox(guild),
            WorldId = guild.WorldId,
        };
    }

    public async Task<_guild_sort_info> SortInfoAsync(Guild guild, int rank)
    {
        return new _guild_sort_info
        {
            GuildUid = (ulong)guild.Id,
            Rank = rank,
            GuildName = guild.Name,
            GuildLevel = (uint)guild.Level,
            GuildMark = (uint)guild.Mark,
            GuildMarkEdge = (uint)guild.MarkEdge,
            GuildMembers = (uint)await guilds.MemberCountAsync(guild.Id),
            GuildMaxMembers = (uint)guilds.MaxMembers(guild.Level),
            TotalCombatPoint = await guilds.TotalCombatPointAsync(guild.Id),
            GuildJoinType = (uint)guild.JoinType,
            JoinLimitCombatPoint = guild.JoinLimitCombatPoint,
            GuildPr = guild.Pr,
        };
    }

    public async Task<_guild_search_info> SearchInfoAsync(Guild guild, int rank)
    {
        return new _guild_search_info
        {
            GuildUid = (ulong)guild.Id,
            Rank = rank,
            GuildName = guild.Name,
            GuildLevel = (uint)guild.Level,
            GuildMark = (uint)guild.Mark,
            GuildMarkEdge = (uint)guild.MarkEdge,
            GuildMembers = (uint)await guilds.MemberCountAsync(guild.Id),
            GuildMaxMembers = (uint)guilds.MaxMembers(guild.Level),
            TotalCombatPoint = await guilds.TotalCombatPointAsync(guild.Id),
            MasterName = guild.MasterName,
        };
    }

    public uint Locate(Character character) => guilds.IsOnline(character.Id) ? (uint)character.Location.StageId : 0;

    public long LogoutTime(Character character)
    {
        if (guilds.IsOnline(character.Id))
        {
            return 0;
        }

        return character.LastLogoutAt is { } lastLogout ? UnixTime.Seconds(lastLogout) : 0;
    }

    public _guild_member_info MemberInfo(GuildMember member, Character? character)
    {
        var simpleInfo = new _guild_member_simple_info
        {
            MemberGrade = (uint)member.Grade,
            ClassId = (uint)(character?.ClassId ?? 0),
            Nickname = character?.Name ?? "",
            GuildCustomTitle = member.CustomTitle,
            MemberJoinTime = UnixTime.Seconds(member.JoinedAt),
        };

        var detailInfo = new _guild_member_detail_info
        {
            Level = (uint)(character?.Level ?? 0),
            Locate = character is null ? 0 : Locate(character),
            LogoutTime = character is null ? 0 : LogoutTime(character),
            CombatPoint = character?.CombatPoint ?? 0,
            PartnerMemberUid = (ulong)member.PartnerMemberId,
            CostGiveCount = member.CostGiveCount,
        };

        detailInfo.AuthList.AddRange(guilds.Authorities(member));

        return new _guild_member_info
        {
            MemberUid = (ulong)member.CharacterId,
            SimpleInfo = simpleInfo,
            DetailInfo = detailInfo,
        };
    }

    public static _guild_member_join_info JoinInfo(Character character, DateTime at)
    {
        return new _guild_member_join_info
        {
            UserUid = (ulong)character.Id,
            Nickname = character.Name,
            Level = (uint)character.Level,
            ClassId = (uint)character.ClassId,
            CombatPoint = (uint)Math.Max(0, character.CombatPoint),
            ReqTime = (ulong)UnixTime.Seconds(at),
        };
    }

    public async Task<List<_guild_member_setting_grade_info>> GradeCountsAsync(long guildId)
    {
        var countsByGrade = await db.Set<GuildMember>()
            .Where(member => member.GuildId == guildId)
            .GroupBy(member => member.Grade)
            .Select(grade => new { Grade = grade.Key, Count = grade.Count() })
            .ToListAsync();

        return Enumerable.Range(1, MemberGradeCount)
            .Select(grade => new _guild_member_setting_grade_info
            {
                Grade = (uint)grade,
                MemberCount = (uint)(countsByGrade.FirstOrDefault(entry => entry.Grade == grade)?.Count ?? 0),
            })
            .ToList();
    }

    public static _guild_history_info HistoryView(GuildHistory history)
    {
        var view = new _guild_history_info
        {
            HistoryUid = history.Id,
            HistoryIndex = history.HistoryIndex,
            HistoryTime = UnixTime.Seconds(history.CreatedAt),
            MemberUid = (ulong)history.MemberId,
        };

        if (history.Text.Length > 0)
        {
            view.ParamList.Add(new _history_param { OrderNum = 1, ParamType = 1, String = history.Text });
        }

        if (history.Num != 0)
        {
            view.ParamList.Add(new _history_param { OrderNum = 2, ParamType = 2, Num = history.Num });
        }

        if (history.CostType != 0)
        {
            view.CostInfo.Add(new _reward_cost_info { CostType = history.CostType, Value = history.CostValue });
        }

        return view;
    }
}
