using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_CANCEL (60329) -> WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_CANCEL. Withdraw
/// my application.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberJoinApplicantCancel)]
public sealed class GuildMemberJoinApplicantCancelHandler(GuildService guilds, GuildMemberService members)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_CANCEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_CANCEL req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_CANCEL { GuildUid = req.GuildUid };

        reply.Result = await Cancel(ctx, req);

        await ctx.SendAsync(PacketType.WorldClientGuildMemberJoinApplicantCancel, reply);
    }

    private async Task<uint> Cancel(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT_CANCEL req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return GuildService.ErrorResult(PacketError.GuildNotExistUser);
        }

        var guildId = (long)req.GuildUid;
        var application = await members.FindRequestAsync(guildId, characterId, GuildJoinRequestKind.Applicant);
        if (application is null)
        {
            return GuildService.ErrorResult(PacketError.GuildNotApplicantMember);
        }

        members.RemoveRequest(application);
        await guilds.SaveAsync();

        var applicationDeleted = new GAME_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_DEL_NOTIFY
        {
            DelUserUid = (ulong)characterId,
        };
        await guilds.BroadcastToManagersAsync(
            application.GuildId,
            "Can_Member",
            PacketType.GameClientGuildMemberJoinApplicantDelNotify,
            applicationDeleted);

        return 0;
    }
}
