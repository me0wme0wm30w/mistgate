using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_INVITE_CANCEL (60332) -> WORLD_CLIENT_GUILD_MEMBER_INVITE_CANCEL. Withdraw an invite.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberInviteCancel)]
public sealed class GuildMemberInviteCancelHandler(GuildService guilds, GuildMemberService members)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_INVITE_CANCEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_INVITE_CANCEL req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_INVITE_CANCEL { TargetUid = req.TargetUid };

        reply.Result = await Cancel(ctx, req, reply);

        await ctx.SendAsync(PacketType.WorldClientGuildMemberInviteCancel, reply);
    }

    private async Task<uint> Cancel(
        PacketContext ctx,
        CLIENT_WORLD_GUILD_MEMBER_INVITE_CANCEL req,
        WORLD_CLIENT_GUILD_MEMBER_INVITE_CANCEL reply)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorResult(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_Member")) return GuildService.ErrorResult(PacketError.GuildNotAuthority);

        var invite = await members.FindRequestAsync(guild.Id, (long)req.TargetUid, GuildJoinRequestKind.Invite);
        if (invite is null) return GuildService.ErrorResult(PacketError.GuildNotInvitingMember);

        reply.GuildUid = (ulong)guild.Id;
        members.RemoveRequest(invite);
        await guilds.SaveAsync();

        var inviteDeleted = new GAME_CLIENT_GUILD_MEMBER_JOIN_INVITE_DEL_NOTIFY { DelUserUid = req.TargetUid };
        await guilds.BroadcastToManagersAsync(
            guild.Id,
            "Can_Member",
            PacketType.GameClientGuildMemberJoinInviteDelNotify,
            inviteDeleted);

        return 0;
    }
}
