using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>
/// Per-member authority overrides, stored as "authorityId:0|1" pairs separated by ';'. An authority without an override
/// falls back to the member's grade.
/// </summary>
internal static class GuildAuthorityOverrides
{
    public static Dictionary<int, bool> Parse(string stored)
    {
        var overrides = new Dictionary<int, bool>();

        foreach (var part in stored.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = part.Split(':');

            if (fields.Length == 2 && int.TryParse(fields[0], out var authorityId))
            {
                overrides[authorityId] = fields[1] == "1";
            }
        }

        return overrides;
    }

    /// <summary>The stored text with <paramref name="changes"/> applied over <paramref name="stored"/>.</summary>
    public static string Apply(string stored, IEnumerable<_guild_member_authority> changes)
    {
        var overrides = Parse(stored);

        foreach (var change in changes)
        {
            overrides[(int)change.AuthorityType] = change.AuthorityValue;
        }

        return string.Join(';', overrides.Select(entry => $"{entry.Key}:{(entry.Value ? 1 : 0)}"));
    }
}
