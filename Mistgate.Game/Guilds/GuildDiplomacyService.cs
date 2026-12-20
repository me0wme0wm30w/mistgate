using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>Guild-to-guild relations: alliances, alliance applications, hostility declarations and attack exceptions.</summary>
public sealed class GuildDiplomacyService(GuildService guilds, GuildViewService guildViews)
{
    /// <summary>Diplomacy state values shown for another guild.</summary>
    public const int StateNone = 0, StateAlliance = 1, StateHostility = 2;

    private DbSet<GuildRelation> Relations => guilds.Db.Set<GuildRelation>();

    public Task<GuildRelation?> FindAsync(long guildId, long targetGuildId, GuildRelationKind kind) =>
        Relations.FirstOrDefaultAsync(relation =>
            relation.GuildId == guildId && relation.TargetGuildId == targetGuildId && relation.Kind == kind);

    public Task<List<GuildRelation>> FromAsync(long guildId, GuildRelationKind kind) =>
        Relations.Where(relation => relation.GuildId == guildId && relation.Kind == kind).ToListAsync();

    public Task<List<GuildRelation>> ToAsync(long guildId, GuildRelationKind kind) =>
        Relations.Where(relation => relation.TargetGuildId == guildId && relation.Kind == kind).ToListAsync();

    public Task<int> CountFromAsync(long guildId, GuildRelationKind kind) =>
        Relations.CountAsync(relation => relation.GuildId == guildId && relation.Kind == kind);

    public GuildRelation Add(long guildId, long targetGuildId, GuildRelationKind kind, DateTime? expiresAt = null)
    {
        var relation = new GuildRelation
        {
            GuildId = guildId,
            TargetGuildId = targetGuildId,
            Kind = kind,
            ExpiresAt = expiresAt,
        };

        Relations.Add(relation);

        return relation;
    }

    public void Remove(GuildRelation relation) => Relations.Remove(relation);

    public Task<bool> IsAlliedAsync(long guildId, long otherGuildId) =>
        Relations.AnyAsync(relation =>
            relation.Kind == GuildRelationKind.Alliance
            && ((relation.GuildId == guildId && relation.TargetGuildId == otherGuildId)
                || (relation.GuildId == otherGuildId && relation.TargetGuildId == guildId)));

    /// <summary>Hostility between two guilds in either direction (expired declarations are dropped).</summary>
    public async Task<GuildRelation?> HostilityAsync(long guildId, long otherGuildId)
    {
        var hostility = await Relations.FirstOrDefaultAsync(relation =>
            relation.Kind == GuildRelationKind.Hostility
            && ((relation.GuildId == guildId && relation.TargetGuildId == otherGuildId)
                || (relation.GuildId == otherGuildId && relation.TargetGuildId == guildId)));

        if (hostility?.ExpiresAt is { } end && end < DateTime.UtcNow)
        {
            Relations.Remove(hostility);
            return null;
        }

        return hostility;
    }

    public static int RemainSeconds(GuildRelation? relation)
    {
        if (relation?.ExpiresAt is not { } end)
        {
            return 0;
        }

        return (int)Math.Max(0, (end - DateTime.UtcNow).TotalSeconds);
    }

    public async Task<int> StateAsync(long myGuildId, long otherGuildId)
    {
        if (await IsAlliedAsync(myGuildId, otherGuildId))
        {
            return StateAlliance;
        }

        if (await HostilityAsync(myGuildId, otherGuildId) is not null)
        {
            return StateHostility;
        }

        return StateNone;
    }

    public async Task<List<_guild_info>> InfosAsync(IEnumerable<long> guildIds)
    {
        var infos = new List<_guild_info>();

        foreach (var guildId in guildIds.Distinct())
        {
            if (await guilds.FindAsync(guildId) is { } guild)
            {
                infos.Add(await guildViews.InfoAsync(guild));
            }
        }

        return infos;
    }

    /// <summary>Drops every relation touching a guild (used on disband).</summary>
    public async Task RemoveAllAsync(long guildId)
    {
        var touching = await Relations
            .Where(relation => relation.GuildId == guildId || relation.TargetGuildId == guildId)
            .ToListAsync();

        Relations.RemoveRange(touching);
    }
}
