using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Persistence;

namespace Mistgate.Game.Characters;

/// <summary>Access to the per-character <see cref="CharacterProfile"/> row (created on first use).</summary>
public sealed class ProfileService(GameDbContext db)
{
    public const int MaxProfileLength = 100;
    public const int MaxCustomTitleLength = 16;

    /// <summary>Current UTC day as yyyyMMdd.</summary>
    public static int Today
    {
        get
        {
            var now = DateTime.UtcNow;

            return now.Year * 10000 + now.Month * 100 + now.Day;
        }
    }

    /// <summary>The profile row; a new one is tracked (not yet saved) when the character has none.</summary>
    public async Task<CharacterProfile> GetAsync(long characterId)
    {
        var profile = await db.Set<CharacterProfile>().FirstOrDefaultAsync(x => x.CharacterId == characterId);
        if (profile is null)
        {
            profile = new CharacterProfile { CharacterId = characterId };
            db.Set<CharacterProfile>().Add(profile);
        }

        return profile;
    }

    /// <summary>Read-only lookup that never creates a row (for viewing other characters).</summary>
    public Task<CharacterProfile?> FindAsync(long characterId)
    {
        return db.Set<CharacterProfile>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.CharacterId == characterId);
    }

    public Task SaveAsync() => db.SaveChangesAsync();
}
