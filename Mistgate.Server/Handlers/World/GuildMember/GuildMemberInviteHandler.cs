using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_INVITE (60330) -> WORLD_CLIENT_GUILD_MEMBER_INVITE {guild_uid, guild_name}. The reply has
/// no result field: on failure guild_uid is 0. The invited player (if online) receives the same message as the invite
/// popup, and the guild's managers get GAME_CLIENT_GUILD_MEMBER_JOIN_INVITE_ADD_NOTIFY.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberInvite)]
public sealed class GuildMemberInviteHandler(GuildService guilds, GuildMemberService members)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_INVITE>
{
    private const int DefaultJoinLevel = 1;
    private const int DefaultMaxPendingInvites = 100;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_INVITE req)
    {
        var targetId = (long)req.TargetUid;

        if (!await CanInviteAsync(ctx, targetId))
        {
            await ctx.SendAsync(PacketType.WorldClientGuildMemberInvite, new WORLD_CLIENT_GUILD_MEMBER_INVITE());
            return;
        }

        var (guild, inviter) = (await guilds.MineAsync(ctx.Session.CharacterId))!.Value;
        var targetCharacter = (await guilds.CharacterAsync(targetId))!;
        var invite = members.AddRequest(guild.Id, targetId, GuildJoinRequestKind.Invite, inviter.CharacterId);
        await guilds.SaveAsync();

        var message = new WORLD_CLIENT_GUILD_MEMBER_INVITE { GuildUid = (ulong)guild.Id, GuildName = guild.Name };
        await ctx.SendAsync(PacketType.WorldClientGuildMemberInvite, message);
        await guilds.SendAsync(targetId, PacketType.WorldClientGuildMemberInvite, message);

        var inviteAdded = new GAME_CLIENT_GUILD_MEMBER_JOIN_INVITE_ADD_NOTIFY
        {
            InviteInfo = GuildViewService.JoinInfo(targetCharacter, invite.CreatedAt),
        };
        await guilds.BroadcastToManagersAsync(
            guild.Id,
            "Can_Member",
            PacketType.GameClientGuildMemberJoinInviteAddNotify,
            inviteAdded);
    }

    private async Task<bool> CanInviteAsync(PacketContext ctx, long targetId)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member)) return false;
        if (!guilds.Can(member, "Can_Member")) return false;
        if (await guilds.CharacterAsync(targetId) is not { } target) return false;
        if (target.Level < guilds.Info("GuildJoinLevel", DefaultJoinLevel)) return false;
        if (await guilds.MemberAsync(targetId) is not null) return false;
        if (await members.FindRequestAsync(guild.Id, targetId, GuildJoinRequestKind.Invite) is not null) return false;

        var pendingInvites = await members.GuildRequestsAsync(guild.Id, GuildJoinRequestKind.Invite);

        return pendingInvites.Count < guilds.Info("GuildInviteRecommandFullCount", DefaultMaxPendingInvites);
    }
}
