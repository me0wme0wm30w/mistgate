using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Persistence;

namespace Mistgate.Game.Social;

/// <summary>Loads the <see cref="SocialCard"/> (guild plate, profile, shown titles) of characters for social lists.</summary>
public sealed class SocialCardService(GameDbContext db)
{
    public async Task<SocialCard> ForAsync(long characterId)
    {
        var cards = await ForAsync([characterId]);

        return cards.GetValueOrDefault(characterId, SocialCard.None);
    }

    /// <summary>Cards of several characters; one without a guild or profile still gets a card with empty parts.</summary>
    public async Task<Dictionary<long, SocialCard>> ForAsync(IEnumerable<long> characterIds)
    {
        var ids = characterIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var memberships = await db.Set<GuildMember>()
            .AsNoTracking()
            .Where(member => ids.Contains(member.CharacterId))
            .Join(
                db.Set<Guild>(),
                member => member.GuildId,
                guild => guild.Id,
                (member, guild) => new { member.CharacterId, Guild = guild })
            .ToDictionaryAsync(row => row.CharacterId, row => row.Guild);

        var profiles = await db.Set<CharacterProfile>()
            .AsNoTracking()
            .Where(profile => ids.Contains(profile.CharacterId))
            .ToDictionaryAsync(profile => profile.CharacterId);

        return ids.ToDictionary(id => id, id => Card(memberships.GetValueOrDefault(id), profiles.GetValueOrDefault(id)));
    }

    private static SocialCard Card(Guild? guild, CharacterProfile? profile)
    {
        return new SocialCard(
            guild is null ? null : GuildService.NameUi(guild),
            profile?.Profile ?? "",
            profile is { CustomTitleShow: true } ? profile.CustomTitle : "",
            profile?.EndlessTitleId ?? 0);
    }
}
