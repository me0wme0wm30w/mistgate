using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using GuildMemberRecord = Mistgate.Domain.Guilds.GuildMember;
using GuildRecord = Mistgate.Domain.Guilds.Guild;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_GRADE_SET (60336) -> WORLD_CLIENT_GUILD_MEMBER_GRADE_SET. Promote / demote a member; grade
/// 1 transfers the mastership (the old master becomes vice master). The target gets
/// WORLD_CLIENT_GUILD_MEMBER_GRADE_SET_TO_TARGET.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberGradeSet)]
public sealed class GuildMemberGradeSetHandler(GuildService guilds, GuildViewService guildViews)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_GRADE_SET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_GRADE_SET req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_GRADE_SET
        {
            TargetMemberUid = req.TargetMemberUid,
            TargetGrade = req.TargetGrade,
        };
        var grade = (int)req.TargetGrade;

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
            await Send(ctx, reply);
            return;
        }

        var target = await guilds.MemberAsync((long)req.TargetMemberUid);
        if (await CheckGradeChange(guild, member, target, grade) is { } error)
        {
            reply.Result = GuildService.ErrorCode(error);
            await Send(ctx, reply);
            return;
        }

        await ApplyGradeAsync(guild, member, target!, grade, reply);
        await Send(ctx, reply);

        await NotifyGradeAsync(target!);
        if (grade == GuildService.GradeMaster)
        {
            await NotifyGradeAsync(member);
            var guildInfo = await guildViews.InfoAsync(guild);
            await guilds.BroadcastAsync(guild.Id, PacketType.WorldClientGuildMyGuildInfo, guildInfo);
        }
    }

    private async Task<PacketError?> CheckGradeChange(
        GuildRecord guild,
        GuildMemberRecord member,
        GuildMemberRecord? target,
        int grade)
    {
        if (target is null || target.GuildId != guild.Id || target.CharacterId == member.CharacterId)
        {
            return PacketError.GuildNotExistMember;
        }

        if (grade is < GuildService.GradeMaster or > GuildService.GradeMember)
        {
            return PacketError.GuildGradeInvalidGrade;
        }

        // Only the master hands over the mastership; other changes need member authority over both grades.
        var allowed = grade == GuildService.GradeMaster
            ? member.Grade == GuildService.GradeMaster
            : guilds.Can(member, "Can_Member") && member.Grade < target.Grade && member.Grade < grade;
        if (!allowed) return PacketError.GuildNotAuthority;

        if (grade == GuildService.GradeVice && target.Grade != GuildService.GradeVice)
        {
            var guildMembers = await guilds.MembersAsync(guild.Id);
            var viceCount = guildMembers.Count(other => other.Grade == GuildService.GradeVice);
            if (viceCount >= guilds.MaxGrade2(guild.Level))
            {
                return PacketError.GuildGradeMemberCountMax;
            }
        }

        return null;
    }

    private async Task ApplyGradeAsync(
        GuildRecord guild,
        GuildMemberRecord member,
        GuildMemberRecord target,
        int grade,
        WORLD_CLIENT_GUILD_MEMBER_GRADE_SET reply)
    {
        var targetCharacter = await guilds.CharacterAsync(target.CharacterId);
        target.Grade = grade;
        reply.TargetMemberName = targetCharacter?.Name ?? "";
        reply.PositionNum = (uint)target.PositionNum;

        if (grade == GuildService.GradeMaster)
        {
            member.Grade = GuildService.GradeVice;
            guild.MasterId = target.CharacterId;
            guild.MasterName = targetCharacter?.Name ?? "";
            reply.OldMasterUid = (ulong)member.CharacterId;
            reply.OldMasterGrade = (uint)member.Grade;
            reply.OldMasterPositionNum = (uint)member.PositionNum;
            guilds.History(guild.Id, GuildService.HistoryMaster, target.CharacterId, reply.TargetMemberName);
        }
        else
        {
            guilds.History(guild.Id, GuildService.HistoryGrade, target.CharacterId, reply.TargetMemberName, grade);
        }

        await guilds.SaveAsync();
        reply.MemberSettingGradeInfo.AddRange(await guildViews.GradeCountsAsync(guild.Id));
    }

    private async Task NotifyGradeAsync(GuildMemberRecord changed)
    {
        var toTarget = new WORLD_CLIENT_GUILD_MEMBER_GRADE_SET_TO_TARGET
        {
            TargetMemberUid = (ulong)changed.CharacterId,
            TargetGrade = (uint)changed.Grade,
        };
        toTarget.AuthList.AddRange(guilds.Authorities(changed));

        await guilds.SendAsync(changed.CharacterId, PacketType.WorldClientGuildMemberGradeSetToTarget, toTarget);
    }

    private static Task Send(PacketContext ctx, WORLD_CLIENT_GUILD_MEMBER_GRADE_SET reply)
    {
        return ctx.SendAsync(PacketType.WorldClientGuildMemberGradeSet, reply);
    }
}
