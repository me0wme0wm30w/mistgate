using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_MY_GUILD_INFO -> WORLD_CLIENT_GUILD_MY_GUILD_INFO (_guild_info; guild_uid 0 = no guild).
/// </summary>
[Packet(PacketType.ClientWorldGuildMyGuildInfo)]
public sealed class GuildMyGuildInfoHandler(GuildService guilds, GuildViewService guildViews)
    : PacketHandler<CLIENT_WORLD_GUILD_MY_GUILD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MY_GUILD_INFO req)
    {
        var info = await guilds.MineAsync(ctx.Session.CharacterId) is (var guild, _)
            ? await guildViews.InfoAsync(guild)
            : new _guild_info();

        await ctx.SendAsync(PacketType.WorldClientGuildMyGuildInfo, info);
    }
}
