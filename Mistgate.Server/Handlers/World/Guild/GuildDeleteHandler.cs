using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_DELETE -> WORLD_CLIENT_GUILD_DELETE. The master disbands the guild (all other members must have
/// left).
/// </summary>
[Packet(PacketType.ClientWorldGuildDelete)]
public sealed class GuildDeleteHandler(
    GuildService guilds,
    GuildLifecycleService guildLifecycle,
    DominionOwnershipService ownership)
    : PacketHandler<CLIENT_WORLD_GUILD_DELETE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_DELETE req)
    {
        var response = new WORLD_CLIENT_GUILD_DELETE();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else if (me.Grade != GuildService.GradeMaster)
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotMaster);
        }
        else if (await guilds.MemberCountAsync(guild.Id) > 1)
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildExistRemainingMember);
        }
        else
        {
            await ownership.ReleaseGuildAsync(guild.Id);
            await guildLifecycle.DeleteAsync(guild);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildDelete, response);
    }
}
