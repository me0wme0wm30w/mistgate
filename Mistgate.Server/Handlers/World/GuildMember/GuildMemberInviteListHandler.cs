using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_INVITE_LIST (60333) -> WORLD_CLIENT_GUILD_MEMBER_INVITE_LIST. Pending invites sent by the
/// guild.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberInviteList)]
public sealed class GuildMemberInviteListHandler(GuildService guilds, GuildMemberService members)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_INVITE_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_INVITE_LIST req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_INVITE_LIST();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else
        {
            var invites = await members.GuildRequestsAsync(guild.Id, GuildJoinRequestKind.Invite);
            reply.InviteList.AddRange(await members.JoinInfosAsync(invites));
        }

        await ctx.SendAsync(PacketType.WorldClientGuildMemberInviteList, reply);
    }
}
