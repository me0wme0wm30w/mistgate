using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_AGREE (60317) -> WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_AGREE. Accept /
/// reject an application.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberJoinApplicantAgree)]
public sealed class GuildMemberJoinApplicantAgreeHandler(
    GuildService guilds,
    GuildLifecycleService guildLifecycle,
    GuildMemberService members) : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_AGREE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_AGREE req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_AGREE { TargetUid = req.TargetUid, Agree = req.Agree };

        reply.Result = await Answer(ctx, req, reply);

        await ctx.SendAsync(PacketType.WorldClientGuildMemberJoinApplicantAgree, reply);
    }

    private async Task<int> Answer(
        PacketContext ctx,
        CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_AGREE req,
        WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_AGREE reply)
    {
        var targetId = (long)req.TargetUid;

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_Member")) return GuildService.ErrorCode(PacketError.GuildNotAuthority);

        var application = await members.FindRequestAsync(guild.Id, targetId, GuildJoinRequestKind.Applicant);
        if (application is null) return GuildService.ErrorCode(PacketError.GuildApplicantNotExist);

        reply.GuildUid = (ulong)guild.Id;

        if (req.Agree && await guilds.CharacterAsync(targetId) is { } target)
        {
            return GuildService.ErrorCode(await guildLifecycle.JoinAsync(guild, target));
        }

        // Rejected, or the applicant's character is gone: drop the application either way.
        members.RemoveRequest(application);
        await guilds.SaveAsync();

        var applicationDeleted = new GAME_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_DEL_NOTIFY { DelUserUid = req.TargetUid };
        await guilds.BroadcastToManagersAsync(
            guild.Id,
            "Can_Member",
            PacketType.GameClientGuildMemberJoinApplicantDelNotify,
            applicationDeleted);

        return req.Agree ? GuildService.ErrorCode(PacketError.GuildNotExistUser) : 0;
    }
}
