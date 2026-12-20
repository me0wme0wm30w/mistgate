using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_INVITE_AGREE (60331) -> WORLD_CLIENT_GUILD_MEMBER_INVITE_AGREE. Accept / refuse a guild
/// invite.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberInviteAgree)]
public sealed class GuildMemberInviteAgreeHandler(
    GuildService guilds,
    GuildLifecycleService guildLifecycle,
    GuildMemberService members) : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_INVITE_AGREE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_INVITE_AGREE req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_INVITE_AGREE
        {
            Agree = req.Agree,
            GuildUid = req.GuildUid,
            TargetUserUid = (ulong)(ctx.Session.CharacterId ?? 0),
        };

        reply.Result = await Answer(ctx, req);

        await ctx.SendAsync(PacketType.WorldClientGuildMemberInviteAgree, reply);
    }

    private async Task<uint> Answer(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_INVITE_AGREE req)
    {
        var guildId = (long)req.GuildUid;

        if (ctx.Session.CharacterId is not { } characterId)
        {
            return GuildService.ErrorResult(PacketError.GuildNotExistUser);
        }

        var character = await guilds.CharacterAsync(characterId);
        if (character is null)
        {
            return GuildService.ErrorResult(PacketError.GuildNotExistUser);
        }

        var invite = await members.FindRequestAsync(guildId, characterId, GuildJoinRequestKind.Invite);
        if (invite is null)
        {
            return GuildService.ErrorResult(PacketError.GuildNotInvitingMember);
        }

        if (await guilds.FindAsync(guildId) is not { } guild)
        {
            members.RemoveRequest(invite);
            await guilds.SaveAsync();
            return GuildService.ErrorResult(PacketError.GuildNotExistGuild);
        }

        if (req.Agree)
        {
            return GuildService.ErrorResult(await guildLifecycle.JoinAsync(guild, character));
        }

        members.RemoveRequest(invite);
        await guilds.SaveAsync();

        var inviteDeleted = new GAME_CLIENT_GUILD_MEMBER_JOIN_INVITE_DEL_NOTIFY { DelUserUid = (ulong)characterId };
        await guilds.BroadcastToManagersAsync(
            guild.Id,
            "Can_Member",
            PacketType.GameClientGuildMemberJoinInviteDelNotify,
            inviteDeleted);

        var refused = new WORLD_CLIENT_GUILD_MEMBER_INVITE_AGREE_NOTIFY_TO_MEMBER
        {
            GuildUid = (ulong)guild.Id,
            TargetUserUid = (ulong)characterId,
            Agree = false,
        };
        await guilds.BroadcastAsync(guild.Id, PacketType.WorldClientGuildMemberInviteAgreeNotifyToMember, refused);

        return 0;
    }
}
