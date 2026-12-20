using Mistgate.Admin.Components.Shared;
using Mistgate.Admin.Outcomes;
using Mistgate.Admin.Security;
using Mistgate.Admin.WorldEvents;
using Mistgate.Game.GuildWars;

namespace Mistgate.Admin.Components.Pages.WorldEvents;

public partial class GuildWarsPage
{
    /// <summary>What the page is for, under its title.</summary>
    private const string Intro = "Every war site's phase on this node's war clock (UTC), with operator runs: open now, end the "
        + "phase, back to the schedule, call the cycle off.";

    private const int PageSize = 25;

    private IReadOnlyList<AdminWarSiteView>? _sites;
    private AdminWarSiteView? _forcing;
    private (AdminWarSiteView Site, GuildWarAction Action)? _confirm;
    private string _kind = "";
    private int _page;

    private List<AdminWarSiteView> Shown => (_sites ?? [])
        .Where(site => _kind.Length == 0 || site.Kind.ToString() == _kind)
        .OrderBy(site => site.Kind)
        .ThenBy(site => site.SiteId)
        .ToList();

    private string ConfirmTitle => _confirm?.Action switch
    {
        GuildWarAction.End => "End the current phase?",
        GuildWarAction.Clear => "Back to the table schedule?",
        _ => "Call the cycle off?",
    };

    private string ConfirmText => _confirm?.Action switch
    {
        GuildWarAction.End => "End phase",
        GuildWarAction.Clear => "Back to schedule",
        _ => "Call off",
    };

    private string ConfirmBody => _confirm is not { } confirm
        ? ""
        : confirm.Action switch
        {
            GuildWarAction.End => $"{Name(confirm.Site)}: the running phase of the operator run ends now (a battle stops and is settled).",
            GuildWarAction.Clear => $"{Name(confirm.Site)}: the operator run is dropped and the site follows its table schedule again.",
            _ => $"{Name(confirm.Site)}: the current cycle is called off, as when too few clans entered.",
        };

    protected override async Task LoadAsync() =>
        _sites = await Services.GetAsync<AdminGuildWarService, IReadOnlyList<AdminWarSiteView>>(service => service.List());

    private static string Name(AdminWarSiteView site) => $"{site.Kind} #{site.SiteId}";

    /// <summary>"no end" windows are shown as open-ended.</summary>
    private string Until(DateTime? end) => end is { Year: >= 9000 } ? "open-ended" : Clock.Format(end);

    private static string PhaseClass(GuildWarPhase phase) => phase switch
    {
        GuildWarPhase.Battle => "text-bg-danger",
        GuildWarPhase.Ready => "text-bg-warning",
        GuildWarPhase.Application or GuildWarPhase.AuctionExtension => "text-bg-info",
        GuildWarPhase.Idle => "badge-muted",
        _ => "text-bg-secondary",
    };

    private void OpenForce(AdminWarSiteView site) => _forcing = site;

    private void Ask((AdminWarSiteView Site, GuildWarAction Action) request) => _confirm = request;

    private void CloseConfirm(bool visible)
    {
        if (!visible)
        {
            _confirm = null;
        }
    }

    private async Task ForceAsync(WarForceInput input)
    {
        var site = _forcing!;
        var request = new AdminWarForceRequest(
            input.Application, input.Round, input.ReadyMinutes, input.BattleMinutes, input.ApplicationMinutes);

        var outcome = await ActAsync<AdminGuildWarService, AdminWarSiteView>(
            AdminRoles.GamemasterPolicy,
            service => service.ForceAsync(site.Kind, site.SiteId, request, Actor),
            view => $"{Name(view)} opened: {view.Phase}.");

        if (outcome.Succeeded)
        {
            _forcing = null;
            await LoadAsync();
        }
    }

    private async Task ConfirmAsync()
    {
        var (site, action) = _confirm!.Value;

        await ActAsync<AdminGuildWarService, AdminWarSiteView>(
            AdminRoles.GamemasterPolicy,
            service => Run(service, site, action),
            view => $"{Name(view)}: now {view.Phase}.");

        _confirm = null;
        await LoadAsync();
    }

    private Task<AdminOutcome<AdminWarSiteView>> Run(AdminGuildWarService service, AdminWarSiteView site, GuildWarAction action) =>
        action switch
        {
            GuildWarAction.End => service.EndAsync(site.Kind, site.SiteId, Actor),
            GuildWarAction.Clear => service.ClearAsync(site.Kind, site.SiteId, Actor),
            _ => service.CancelAsync(site.Kind, site.SiteId, Actor),
        };
}
