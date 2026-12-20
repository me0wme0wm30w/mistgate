using Mistgate.Game.Guilds;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>CLIENT_WORLD_GUILD_SORT_LIST -> WORLD_CLIENT_GUILD_SORT_LIST. Guild search / ranking pages.</summary>
[Packet(PacketType.ClientWorldGuildSortList)]
public sealed class GuildSortListHandler(GuildMemberService members, WorldRegistry worlds)
    : PacketHandler<CLIENT_WORLD_GUILD_SORT_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_SORT_LIST req)
    {
        var worldId = req.TargetWorldId != 0 ? req.TargetWorldId : worlds.WorldOf(ctx.Session);
        var page = await members.SearchPageAsync(worldId, req.RequestPage, req.SortOptionType);

        var response = new WORLD_CLIENT_GUILD_SORT_LIST
        {
            RequestPage = req.RequestPage,
            TargetWorldId = req.TargetWorldId,
        };
        response.GuildSearchList.AddRange(page);

        if (ctx.Session.CharacterId is { } characterId)
        {
            var (invites, applications) = await members.RequestCountsAsync(characterId);
            response.GuildInviteCount = invites;
            response.GuildApplicantCount = applications;
        }

        await ctx.SendAsync(PacketType.WorldClientGuildSortList, response);
    }
}
