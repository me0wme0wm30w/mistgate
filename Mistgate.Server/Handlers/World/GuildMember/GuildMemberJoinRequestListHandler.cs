using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_JOIN_REQUEST_LIST (60338) -> WORLD_CLIENT_GUILD_MEMBER_JOIN_REQUEST_LIST. Invites +
/// applications of the guild.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberJoinRequestList)]
public sealed class GuildMemberJoinRequestListHandler(GuildService guilds, GuildMemberService members)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_JOIN_REQUEST_LIST>
{
    private const int DefaultMaxRequests = 100;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_JOIN_REQUEST_LIST req)
    {
        var maxRequests = (uint)guilds.Info("GuildInviteRecommandFullCount", DefaultMaxRequests);
        var reply = new WORLD_CLIENT_GUILD_MEMBER_JOIN_REQUEST_LIST
        {
            MaxInviteCount = maxRequests,
            MaxApplicantCount = maxRequests,
        };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else
        {
            var invites = await members.GuildRequestsAsync(guild.Id, GuildJoinRequestKind.Invite);
            reply.InviteList.AddRange(await members.JoinInfosAsync(invites));

            var applications = await members.GuildRequestsAsync(guild.Id, GuildJoinRequestKind.Applicant);
            reply.ApplicantList.AddRange(await members.JoinInfosAsync(applications));
        }

        await ctx.SendAsync(PacketType.WorldClientGuildMemberJoinRequestList, reply);
    }
}
