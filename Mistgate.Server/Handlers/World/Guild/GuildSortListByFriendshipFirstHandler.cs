using Mistgate.Game.Guilds;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_SORT_LIST_BY_FRIENDSHIP_FIRST -> WORLD_CLIENT_GUILD_SORT_LIST_BY_FRIENDSHIP_FIRST.
/// Guild list with the guilds of the caller's allies first, then the normal ranking order.
/// </summary>
[Packet(PacketType.ClientWorldGuildSortListByFriendshipFirst)]
public sealed class GuildSortListByFriendshipFirstHandler(GuildMemberService members, WorldRegistry worlds)
    : PacketHandler<CLIENT_WORLD_GUILD_SORT_LIST_BY_FRIENDSHIP_FIRST>
{
    private const int DefaultSortOption = 0;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_SORT_LIST_BY_FRIENDSHIP_FIRST req)
    {
        var worldId = worlds.WorldOf(ctx.Session);
        var page = await members.SearchPageAsync(worldId, req.RequestPage, DefaultSortOption, ctx.Session.CharacterId);

        var response = new WORLD_CLIENT_GUILD_SORT_LIST_BY_FRIENDSHIP_FIRST { RequestPage = req.RequestPage };
        response.GuildSearchList.AddRange(page);

        await ctx.SendAsync(PacketType.WorldClientGuildSortListByFriendshipFirst, response);
    }
}
