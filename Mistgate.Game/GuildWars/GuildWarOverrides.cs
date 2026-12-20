using System.Collections.Concurrent;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// Operator overrides of the war calendar (GM /war commands and ServerConfig.Developer.GuildWarForceStart): per site, a run of phases
/// back to back that replaces the table schedule until its last phase ends.
/// </summary>
internal sealed class GuildWarOverrides
{
    private readonly ConcurrentDictionary<GuildWarSite, List<GuildWarSegment>> _forced = new();

    /// <summary>The override phase running at <paramref name="now"/> (null = none; an expired override is dropped).</summary>
    public GuildWarSegment? Running(GuildWarSite site, long now)
    {
        if (!_forced.TryGetValue(site, out var segments))
        {
            return null;
        }

        if (segments.FirstOrDefault(s => s.Contains(now)) is { } running)
        {
            return running;
        }

        if (segments.Count == 0 || segments.Max(s => s.End) <= now)
        {
            _forced.TryRemove(site, out _);
        }

        return null;
    }

    /// <summary>Replace the site's override by <paramref name="phases"/> run back to back from <paramref name="now"/>.</summary>
    public List<GuildWarSegment> Replace(
        GuildWarSite site,
        IEnumerable<(GuildWarPhase Phase, int Round, long Seconds)> phases,
        long now)
    {
        var segments = Build(site, phases, now);
        _forced[site] = segments;

        return segments;
    }

    /// <summary>End the current phase now: an override shifts its remaining phases, a scheduled battle gets a short result phase.</summary>
    public bool Cut(GuildWarSite site, long now, GuildWarSchedule schedule)
    {
        if (!_forced.TryGetValue(site, out var segments))
        {
            return CutScheduledBattle(site, now, schedule);
        }

        var currentIndex = segments.FindIndex(s => s.Contains(now));
        if (currentIndex < 0)
        {
            return false;
        }

        var shift = segments[currentIndex].End - now;
        for (var i = currentIndex; i < segments.Count; i++)
        {
            var start = i == currentIndex ? segments[i].Start : segments[i].Start - shift;
            segments[i] = segments[i] with { Start = start, End = segments[i].End - shift };
        }

        return true;
    }

    public bool Clear(GuildWarSite site) => _forced.TryRemove(site, out _);

    /// <summary>The site has an operator override (running or still to come).</summary>
    public bool Has(GuildWarSite site) => _forced.ContainsKey(site);

    /// <summary>Every phase of every override, site by site.</summary>
    public List<GuildWarSegment> All() => _forced.Values.SelectMany(segments => segments.ToList()).ToList();

    /// <summary>Put saved overrides back (restart); those whose last phase is over are dropped.</summary>
    public void Restore(IEnumerable<GuildWarSegment> segments, long now)
    {
        var bySite = segments.GroupBy(segment => new GuildWarSite(segment.Kind, segment.SiteId));

        foreach (var site in bySite.Where(site => site.Max(segment => segment.End) > now))
        {
            _forced[site.Key] = site.OrderBy(segment => segment.Start).ToList();
        }
    }

    private bool CutScheduledBattle(GuildWarSite site, long now, GuildWarSchedule schedule)
    {
        var current = schedule.Current(site, now);
        if (current.Phase is not (GuildWarPhase.Ready or GuildWarPhase.Battle))
        {
            return false;
        }

        var resultPhase = new GuildWarSegment(site.Kind, site.SiteId, current.Round, GuildWarPhase.Ended,
            now, now + GuildWarSchedule.ShortEndSeconds, current.Cycle, current.BattleStart, now);

        _forced[site] = [current with { End = now, Forced = false }, resultPhase];

        return true;
    }

    private static List<GuildWarSegment> Build(
        GuildWarSite site,
        IEnumerable<(GuildWarPhase Phase, int Round, long Seconds)> phases,
        long now)
    {
        // Each operator run is its own cycle: results are stored under -cycle and later forced rounds chain on the
        // latest results.
        var cycle = now;
        var start = now;
        var segments = new List<GuildWarSegment>();
        var steps = phases.Where(p => p.Seconds > 0).ToList();

        foreach (var (phase, round, seconds) in steps)
        {
            var battle = steps.FirstOrDefault(p => p.Round == round && p.Phase == GuildWarPhase.Battle);

            var battleStart = phase switch
            {
                GuildWarPhase.Ready => start + seconds,
                GuildWarPhase.Ended => segments.LastOrDefault(s => s.Phase == GuildWarPhase.Battle)?.Start ?? start,
                _ => start,
            };
            var battleEnd = phase == GuildWarPhase.Ended ? start : battleStart + battle.Seconds;

            var segment = new GuildWarSegment(site.Kind, site.SiteId, round, phase,
                start, start + seconds, cycle, battleStart, battleEnd)
            {
                Forced = true,
            };
            segments.Add(segment);

            start += seconds;
        }

        return segments;
    }
}
