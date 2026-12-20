using Mistgate.Domain.Characters;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using GuildMemberRecord = Mistgate.Domain.Guilds.GuildMember;
using GuildRecord = Mistgate.Domain.Guilds.Guild;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_SETTING_INFO (60339) -> WORLD_CLIENT_GUILD_MEMBER_SETTING_INFO. Member detail popup
/// (grade, authorities, partner).
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberSettingInfo)]
public sealed class GuildMemberSettingInfoHandler(GuildService guilds, GuildViewService guildViews)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_SETTING_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_SETTING_INFO req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_SETTING_INFO { TargetUid = req.TargetUid };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else if (await guilds.MemberAsync((long)req.TargetUid) is not { } target
                 || target.GuildId != guild.Id
                 || await guilds.CharacterAsync(target.CharacterId) is not { } character)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotExistMember);
        }
        else
        {
            await FillAsync(reply, guild, member, target, character);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildMemberSettingInfo, reply);
    }

    private async Task FillAsync(
        WORLD_CLIENT_GUILD_MEMBER_SETTING_INFO reply,
        GuildRecord guild,
        GuildMemberRecord member,
        GuildMemberRecord target,
        Character character)
    {
        reply.Name = character.Name;
        reply.CustomTitle = target.CustomTitle;
        reply.ClassIndex = character.ClassId;
        reply.Level = (uint)character.Level;
        reply.PowerPoint = character.CombatPoint;
        reply.MemberGrade = (uint)target.Grade;
        reply.PartnerMemberUid = (ulong)target.PartnerMemberId;

        if (target.PartnerMemberId != 0)
        {
            reply.PartnerMemberName = (await guilds.CharacterAsync(target.PartnerMemberId))?.Name ?? "";
        }

        reply.LogoutTime = guildViews.LogoutTime(character);
        reply.Locate = guildViews.Locate(character);
        reply.MaxGrade2MemberCount = (uint)guilds.MaxGrade2(guild.Level);
        reply.GradeInfo.AddRange(await guildViews.GradeCountsAsync(guild.Id));
        reply.AuthList.AddRange(guilds.Authorities(target));
        reply.PositionNum = (uint)target.PositionNum;

        if (member.Grade == GuildService.GradeMaster)
        {
            var positions = guilds.Data.Table("GUILD_POSITION").Rows
                .Select(row => (uint)row.Int("Number"))
                .Distinct();
            reply.CanChangePosition.AddRange(positions);
        }
    }
}
