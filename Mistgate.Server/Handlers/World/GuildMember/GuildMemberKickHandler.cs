using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_KICK (60313) -> WORLD_CLIENT_GUILD_MEMBER_KICK. Expel a lower-grade member.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberKick)]
public sealed class GuildMemberKickHandler(GuildService guilds, GuildLifecycleService guildLifecycle)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_KICK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_KICK req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_KICK();

        reply.Result = await Kick(ctx, req);

        await ctx.SendAsync(PacketType.WorldClientGuildMemberKick, reply);
    }

    private async Task<uint> Kick(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_KICK req)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorResult(PacketError.GuildNotMember);
        }

        var target = await guilds.MemberAsync((long)req.TargetUid);
        if (target is null || target.GuildId != guild.Id || target.CharacterId == member.CharacterId)
        {
            return GuildService.ErrorResult(PacketError.GuildNotExistMember);
        }

        if (!guilds.Can(member, "Can_Member") || member.Grade >= target.Grade)
        {
            return GuildService.ErrorResult(PacketError.GuildNotAuthority);
        }

        var targetName = (await guilds.CharacterAsync(target.CharacterId))?.Name ?? "";
        await guildLifecycle.RemoveMemberAsync(guild, target, kicked: true, targetName);

        return 0;
    }
}
