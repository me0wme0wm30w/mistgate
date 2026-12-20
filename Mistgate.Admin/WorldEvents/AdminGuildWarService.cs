using Mistgate.Admin.Audit;
using Mistgate.Admin.Outcomes;
using Mistgate.Game.GuildWars;

namespace Mistgate.Admin.WorldEvents;

/// <summary>
/// Guild wars in the admin panel: every site's phase, and the operator overrides of the war calendar
/// (Game.GuildWars.GuildWarRegistry): open a site now, end the running phase of an override, go back to the table
/// schedule, call the current cycle off. The war clock runs on the node hosting the cross-server content.
/// Sealing sites is the GuildWarSealedSites setting.
/// </summary>
public sealed class AdminGuildWarService(GuildWarRegistry wars, AdminAuditService audit)
{
    public const int MaxMinutes = 1440;
    public const int MaxRound = 10;

    public IReadOnlyList<AdminWarSiteView> List() => wars.Sites.Select(View).ToList();

    public async Task<AdminOutcome<AdminWarSiteView>> ForceAsync(
        GuildWarKind kind,
        int siteId,
        AdminWarForceRequest request,
        string actor)
    {
        if (Find(kind, siteId) is not { } site)
        {
            return AdminOutcome<AdminWarSiteView>.NotFound("no such war site");
        }

        if (ForceProblem(request) is { } problem)
        {
            return AdminOutcome<AdminWarSiteView>.Invalid(problem);
        }

        var phases = request.Application
            ? GuildWarForceEntry.ApplicationPhases(request.ApplicationMinutes * 60L)
            : GuildWarForceEntry.BattlePhases(request.Round, request.BattleMinutes * 60L, request.ReadyMinutes * 60L);

        wars.Force(site, phases);
        await wars.TickAsync();

        var details = request.Application
            ? $"application {request.ApplicationMinutes} min"
            : $"round {request.Round}: ready {request.ReadyMinutes} min, battle {request.BattleMinutes} min";

        return await DoneAsync(site, AdminActions.WarForce, actor, details);
    }

    /// <summary>End the current phase of an operator run now (a battle stops and is settled).</summary>
    public async Task<AdminOutcome<AdminWarSiteView>> EndAsync(GuildWarKind kind, int siteId, string actor)
    {
        if (Find(kind, siteId) is not { } site)
        {
            return AdminOutcome<AdminWarSiteView>.NotFound("no such war site");
        }

        if (!wars.CutCurrent(site))
        {
            return AdminOutcome<AdminWarSiteView>.Conflict("no operator run is in progress on this site");
        }

        await wars.TickAsync();

        return await DoneAsync(site, AdminActions.WarEnd, actor, null);
    }

    /// <summary>Drop the operator run: the site follows its table schedule again.</summary>
    public async Task<AdminOutcome<AdminWarSiteView>> ClearAsync(GuildWarKind kind, int siteId, string actor)
    {
        if (Find(kind, siteId) is not { } site)
        {
            return AdminOutcome<AdminWarSiteView>.NotFound("no such war site");
        }

        if (!wars.ClearForce(site))
        {
            return AdminOutcome<AdminWarSiteView>.Conflict("the site has no operator run");
        }

        await wars.TickAsync();

        return await DoneAsync(site, AdminActions.WarClear, actor, null);
    }

    /// <summary>Call the site's current cycle off (as when too few clans entered).</summary>
    public async Task<AdminOutcome<AdminWarSiteView>> CancelAsync(GuildWarKind kind, int siteId, string actor)
    {
        if (Find(kind, siteId) is not { } site)
        {
            return AdminOutcome<AdminWarSiteView>.NotFound("no such war site");
        }

        var current = wars.Current(site);
        if (current.Phase == GuildWarPhase.Idle || current.Cancelled)
        {
            return AdminOutcome<AdminWarSiteView>.Conflict("no cycle is running on this site");
        }

        wars.Cancel(current);
        await wars.TickAsync();

        return await DoneAsync(site, AdminActions.WarCancel, actor, $"cycle {current.Cycle}");
    }

    private GuildWarSite? Find(GuildWarKind kind, int siteId) =>
        wars.Sites.FirstOrDefault(site => site.Kind == kind && site.SiteId == siteId);

    private async Task<AdminOutcome<AdminWarSiteView>> DoneAsync(GuildWarSite site, string action, string actor, string? details)
    {
        var view = View(site);
        await audit.WriteAsync(actor, action, $"guildwar:{site.Kind}:{site.SiteId}", null, $"{view.Phase} r{view.Round}", details);

        return AdminOutcome<AdminWarSiteView>.Ok(view);
    }

    private AdminWarSiteView View(GuildWarSite site)
    {
        var segment = wars.Current(site);

        return new AdminWarSiteView(
            site.Kind,
            site.SiteId,
            segment.Phase,
            segment.Round,
            Utc(segment.Start),
            Utc(segment.End),
            segment.BattleStart > 0 ? Utc(segment.BattleStart) : null,
            segment.BattleEnd > 0 ? Utc(segment.BattleEnd) : null,
            segment.Forced,
            segment.Sealed,
            segment.Cancelled);
    }

    private static string? ForceProblem(AdminWarForceRequest request)
    {
        var minutes = new[] { request.ReadyMinutes, request.BattleMinutes, request.ApplicationMinutes };
        if (minutes.Any(value => value is < 1 or > MaxMinutes))
        {
            return $"minutes must be 1-{MaxMinutes}";
        }

        return request.Round is < 1 or > MaxRound ? $"round must be 1-{MaxRound}" : null;
    }

    /// <summary>Unix seconds as UTC; a far-future end (no end) is clamped to the last representable second.</summary>
    private static DateTime Utc(long unixSeconds) =>
        DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(unixSeconds, 0, DateTimeOffset.MaxValue.ToUnixTimeSeconds())).UtcDateTime;
}
