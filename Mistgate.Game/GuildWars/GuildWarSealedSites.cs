namespace Mistgate.Game.GuildWars;

/// <summary>
/// The operator's seal list (ServerConfig.GuildWarSealedSites, "Kind:siteId" entries): strong points, dark altars and
/// plunders that do not take place. Other kinds and malformed entries are ignored.
/// </summary>
public static class GuildWarSealedSites
{
    public static HashSet<GuildWarSite> Parse(IEnumerable<string> entries)
    {
        var sites = new HashSet<GuildWarSite>();

        foreach (var entry in entries)
        {
            var parts = entry.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length != 2
                || !Enum.TryParse<GuildWarKind>(parts[0], true, out var kind)
                || !int.TryParse(parts[1], out var siteId))
            {
                continue;
            }

            if (kind is GuildWarKind.StrongPoint or GuildWarKind.DarkAltar or GuildWarKind.Plunder)
            {
                sites.Add(new GuildWarSite(kind, siteId));
            }
        }

        return sites;
    }
}
