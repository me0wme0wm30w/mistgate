using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_LEAVE (60309) -> WORLD_CLIENT_GUILD_MEMBER_LEAVE. Leave the guild (the master must hand
/// over or disband).
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberLeave)]
public sealed class GuildMemberLeaveHandler(GuildService guilds, GuildLifecycleService guildLifecycle)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_LEAVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_LEAVE req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_LEAVE();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else if (member.Grade == GuildService.GradeMaster)
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildMemberLeaveMasterCanNotLeave);
        }
        else
        {
            var name = (await guilds.CharacterAsync(member.CharacterId))?.Name ?? "";
            await guildLifecycle.RemoveMemberAsync(guild, member, kicked: false, name);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildMemberLeave, reply);
    }
}
