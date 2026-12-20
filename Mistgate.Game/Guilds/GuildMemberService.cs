using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>Invites, applications and guild search on top of <see cref="GuildService"/>.</summary>
public sealed class GuildMemberService(GuildService guilds, GuildViewService guildViews, GuildDiplomacyService diplomacy)
{
    private DbSet<GuildJoinRequest> Requests => guilds.Db.Set<GuildJoinRequest>();

    public Task<GuildJoinRequest?> FindRequestAsync(long guildId, long characterId, GuildJoinRequestKind kind) =>
        Requests.FirstOrDefaultAsync(request =>
            request.GuildId == guildId && request.CharacterId == characterId && request.Kind == kind);

    public Task<List<GuildJoinRequest>> GuildRequestsAsync(long guildId, GuildJoinRequestKind kind) =>
        Requests
            .Where(request => request.GuildId == guildId && request.Kind == kind)
            .OrderBy(request => request.CreatedAt)
            .ToListAsync();

    public Task<List<GuildJoinRequest>> MyRequestsAsync(long characterId, GuildJoinRequestKind kind) =>
        Requests
            .Where(request => request.CharacterId == characterId && request.Kind == kind)
            .OrderBy(request => request.CreatedAt)
            .ToListAsync();

    public async Task<(int Invites, int Applications)> RequestCountsAsync(long characterId)
    {
        var invites = await Requests.CountAsync(request =>
            request.CharacterId == characterId && request.Kind == GuildJoinRequestKind.Invite);

        var applications = await Requests.CountAsync(request =>
            request.CharacterId == characterId && request.Kind == GuildJoinRequestKind.Applicant);

        return (invites, applications);
    }

    public GuildJoinRequest AddRequest(long guildId, long characterId, GuildJoinRequestKind kind, long by)
    {
        var request = new GuildJoinRequest { GuildId = guildId, CharacterId = characterId, Kind = kind, RequestedBy = by };
        Requests.Add(request);

        return request;
    }

    public void RemoveRequest(GuildJoinRequest request) => Requests.Remove(request);

    /// <summary>Join infos of the characters behind a list of requests.</summary>
    public async Task<List<_guild_member_join_info>> JoinInfosAsync(IEnumerable<GuildJoinRequest> requests)
    {
        var requestList = requests.ToList();
        var characters = await guilds.CharactersAsync(requestList.Select(request => request.CharacterId));

        return requestList
            .Where(request => characters.ContainsKey(request.CharacterId))
            .Select(request => GuildViewService.JoinInfo(characters[request.CharacterId], request.CreatedAt))
            .ToList();
    }

    /// <summary>Drops requests of a character whose guild no longer exists.</summary>
    public async Task PruneRequestsAsync(long characterId)
    {
        var mine = await Requests.Where(request => request.CharacterId == characterId).ToListAsync();
        var guildIds = mine.Select(request => request.GuildId).Distinct().ToList();

        var existing = await guilds.Db.Set<Guild>()
            .Where(guild => guildIds.Contains(guild.Id))
            .Select(guild => guild.Id)
            .ToListAsync();

        Requests.RemoveRange(mine.Where(request => !existing.Contains(request.GuildId)));
        await guilds.SaveAsync();
    }

    /// <summary>One page of the guild ranking, optionally of one world and with a character's allies first.</summary>
    public async Task<List<_guild_sort_info>> SearchPageAsync(int worldId, int page, int sortOption, long? alliesFirstFor = null)
    {
        var ranked = (await RankedAsync(worldId))
            .Select((guild, index) => (Guild: guild, Rank: index + 1))
            .ToList();

        if (alliesFirstFor is { } characterId && await guilds.MineAsync(characterId) is (var myGuild, _))
        {
            var alliances = await diplomacy.FromAsync(myGuild.Id, GuildRelationKind.Alliance);
            var allies = alliances.Select(relation => relation.TargetGuildId).ToHashSet();

            ranked = ranked
                .OrderByDescending(entry => allies.Contains(entry.Guild.Id))
                .ThenBy(entry => entry.Rank)
                .ToList();
        }

        var skip = Math.Max(0, page - 1) * GuildService.PageSize;
        var pageInfos = new List<_guild_sort_info>();

        foreach (var (guild, rank) in ranked.Skip(skip).Take(GuildService.PageSize))
        {
            pageInfos.Add(await guildViews.SortInfoAsync(guild, rank));
        }

        return pageInfos;
    }

    /// <summary>
    /// Guilds of the world whose name contains <paramref name="text"/> (case-insensitive), in ranking order with their
    /// ranking position; one page of <see cref="GuildService.PageSize"/>.
    /// </summary>
    public async Task<List<_guild_search_info>> SearchByNameAsync(int worldId, string text, int page)
    {
        var searchText = (text ?? "").Trim();
        if (searchText.Length == 0)
        {
            return [];
        }

        var matches = (await RankedAsync(worldId))
            .Select((guild, index) => (Guild: guild, Rank: index + 1))
            .Where(entry => entry.Guild.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase))
            .Skip(Math.Max(0, page - 1) * GuildService.PageSize)
            .Take(GuildService.PageSize);

        var infos = new List<_guild_search_info>();
        foreach (var (guild, rank) in matches)
        {
            infos.Add(await guildViews.SearchInfoAsync(guild, rank));
        }

        return infos;
    }

    /// <summary>The guilds of a world (0 = all) in ranking order: level, then exp.</summary>
    private Task<List<Guild>> RankedAsync(int worldId)
    {
        var query = guilds.Db.Set<Guild>().AsQueryable();
        if (worldId > 0)
        {
            query = query.Where(guild => guild.WorldId == worldId);
        }

        return query
            .OrderByDescending(guild => guild.Level)
            .ThenByDescending(guild => guild.Exp)
            .ThenBy(guild => guild.Id)
            .ToListAsync();
    }
}
