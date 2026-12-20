using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_LIST (60334) -> WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_LIST. Pending
/// applications.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberJoinApplicantList)]
public sealed class GuildMemberJoinApplicantListHandler(GuildService guilds, GuildMemberService members)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_LIST req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_LIST();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else
        {
            var applications = await members.GuildRequestsAsync(guild.Id, GuildJoinRequestKind.Applicant);
            reply.ApplicantList.AddRange(await members.JoinInfosAsync(applications));
        }

        await ctx.SendAsync(PacketType.WorldClientGuildMemberJoinApplicantList, reply);
    }
}
