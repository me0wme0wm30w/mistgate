using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_AUTHORITY_SET (60555) -> WORLD_CLIENT_GUILD_MEMBER_AUTHORITY_SET. The master grants /
/// revokes individual authorities.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberAuthoritySet)]
public sealed class GuildMemberAuthoritySetHandler(GuildService guilds)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_AUTHORITY_SET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_AUTHORITY_SET req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_AUTHORITY_SET { TargetUserUid = req.TargetUserUid };

        reply.Result = await SetAuthorities(ctx, req, reply);

        await ctx.SendAsync(PacketType.WorldClientGuildMemberAuthoritySet, reply);
    }

    private async Task<int> SetAuthorities(
        PacketContext ctx,
        CLIENT_WORLD_GUILD_MEMBER_AUTHORITY_SET req,
        WORLD_CLIENT_GUILD_MEMBER_AUTHORITY_SET reply)
    {
        var validTypes = guilds.AuthorityRows
            .Select(row => (uint)row.Int("AuthorityId"))
            .ToHashSet();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (member.Grade != GuildService.GradeMaster)
        {
            return GuildService.ErrorCode(PacketError.GuildNotMaster);
        }

        var target = await guilds.MemberAsync((long)req.TargetUserUid);
        if (target is null || target.GuildId != guild.Id)
        {
            return GuildService.ErrorCode(PacketError.GuildNotExistMember);
        }

        if (target.Grade == GuildService.GradeMaster)
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (req.AuthorityInfoList.Any(authority => !validTypes.Contains(authority.AuthorityType)))
        {
            return GuildService.ErrorCode(PacketError.GuildInvalidAuthorityType);
        }

        GuildService.SetOverrides(target, req.AuthorityInfoList);
        await guilds.SaveAsync();

        var authorities = guilds.Authorities(target);
        reply.AuthorityInfoList.AddRange(authorities);

        var toTarget = new WORLD_CLIENT_GUILD_MEMBER_GRADE_SET_TO_TARGET
        {
            TargetMemberUid = (ulong)target.CharacterId,
            TargetGrade = (uint)target.Grade,
        };
        toTarget.AuthList.AddRange(authorities);
        await guilds.SendAsync(target.CharacterId, PacketType.WorldClientGuildMemberGradeSetToTarget, toTarget);

        return 0;
    }
}
