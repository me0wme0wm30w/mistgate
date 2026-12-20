using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Persistence;

namespace Mistgate.Game.Guilds;

/// <summary>Clan ranking inside a world (level, then exp, then age) as the world-travel features use it.</summary>
public sealed class GuildRankService(GameDbContext db)
{
    /// <summary>1-based rank of a clan among the clans of its world (level, then exp).</summary>
    public async Task<int> GuildRankAsync(Guild guild)
    {
        var clansAhead = await db.Set<Guild>().CountAsync(other =>
            other.WorldId == guild.WorldId
            && (other.Level > guild.Level
                || (other.Level == guild.Level && other.Exp > guild.Exp)
                || (other.Level == guild.Level && other.Exp == guild.Exp && other.Id < guild.Id)));

        return 1 + clansAhead;
    }

    /// <summary>The character's clan rank (0 = no clan).</summary>
    public async Task<int> GuildRankOfAsync(long characterId)
    {
        var member = await db.Set<GuildMember>().FirstOrDefaultAsync(x => x.CharacterId == characterId);
        if (member is null)
        {
            return 0;
        }

        var guild = await db.Set<Guild>().FirstOrDefaultAsync(x => x.Id == member.GuildId);

        return guild is null ? 0 : await GuildRankAsync(guild);
    }
}
