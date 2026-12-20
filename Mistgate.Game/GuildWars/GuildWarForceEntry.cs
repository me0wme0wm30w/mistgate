namespace Mistgate.Game.GuildWars;

/// <summary>
/// An operator force-start entry (ServerConfig.Developer.GuildWarForceStart, GM commands):
/// "Kind[:site[:round[:battleMinutes[:readyMinutes]]]]" -> the site and its phases (ready, battle, a short result phase).
/// A missing site is the kind's first site.
/// </summary>
public static class GuildWarForceEntry
{
    private const int DefaultBattleMinutes = 30;
    private const int DefaultReadyMinutes = 1;
    private const long MatchedSeconds = 86400;

    public static (GuildWarSite Site, List<(GuildWarPhase, int, long)> Phases)? Parse(
        string entry,
        IEnumerable<GuildWarSite> sites)
    {
        var parts = entry.Split(':', StringSplitOptions.TrimEntries);
        if (!Enum.TryParse<GuildWarKind>(parts[0], true, out var kind))
        {
            return null;
        }

        int Part(int index, int fallback) =>
            index < parts.Length && int.TryParse(parts[index], out var value) ? value : fallback;

        var defaultSiteId = sites.FirstOrDefault(candidate => candidate.Kind == kind)?.SiteId ?? 1;
        var site = new GuildWarSite(kind, Part(1, defaultSiteId));
        var round = Part(2, 1);
        var battleSeconds = Part(3, DefaultBattleMinutes) * 60L;
        var readySeconds = Part(4, DefaultReadyMinutes) * 60L;

        return (site, BattlePhases(round, battleSeconds, readySeconds));
    }

    /// <summary>A round opened now: ready, battle, then the short result phase.</summary>
    public static List<(GuildWarPhase, int, long)> BattlePhases(int round, long battleSeconds, long readySeconds) =>
    [
        (GuildWarPhase.Ready, round, readySeconds),
        (GuildWarPhase.Battle, round, battleSeconds),
        (GuildWarPhase.Ended, round, GuildWarSchedule.ShortEndSeconds),
    ];

    /// <summary>Registration / bidding opened now, then a day with the bracket / attacker fixed.</summary>
    public static List<(GuildWarPhase, int, long)> ApplicationPhases(long applicationSeconds) =>
    [
        (GuildWarPhase.Application, 0, applicationSeconds),
        (GuildWarPhase.Matched, 0, MatchedSeconds),
    ];
}
