using System.Text.Json;
using Mistgate.Admin.Outcomes;
using Mistgate.Admin.Security;
using Mistgate.Admin.Settings;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Components.Pages.Settings;

public partial class SettingsPage
{
    public const int HistoryLimit = 100;

    /// <summary>What the page is for, under its title.</summary>
    private const string Intro = "Operator values are stored in the database on top of the configuration files. Live settings "
        + "apply at once, the others at the next start.";

    private List<AdminSettingView>? _settings;
    private string _group = "";
    private string _search = "";
    private bool _canEdit;
    private AdminSettingView? _historyOf;
    private IReadOnlyList<AdminAuditEntry>? _history;

    private IReadOnlyList<string> Groups => (_settings ?? []).Select(setting => setting.Group).Distinct().ToList();

    private bool Searching => _search.Trim().Length > 0;

    private IReadOnlyList<AdminSettingView> Pending => (_settings ?? []).Where(setting => setting.RestartPending).ToList();

    private IReadOnlyList<AdminSettingView> Shown => Searching
        ? (_settings ?? []).Where(Matches).ToList()
        : (_settings ?? []).Where(setting => setting.Group == _group).ToList();

    protected override async Task LoadAsync()
    {
        _canEdit = await MayAsync(AdminRoles.OwnerPolicy);
        _settings = (await Services.GetAsync<AdminSettingsService, IReadOnlyList<AdminSettingView>>(
            service => service.List())).ToList();

        if (!Groups.Contains(_group))
        {
            _group = Groups.FirstOrDefault() ?? "";
        }
    }

    private bool IsActive(string group) => !Searching && group == _group;

    private string GroupClass(string group) =>
        "list-group-item list-group-item-action d-flex align-items-center gap-2" + (IsActive(group) ? " active" : "");

    private int CountIn(string group) => (_settings ?? []).Count(setting => setting.Group == group);

    private int ModifiedIn(string group) =>
        (_settings ?? []).Count(setting => setting.Group == group && setting.Override is not null);

    private void Select(string group)
    {
        _group = group;
        _search = "";
    }

    private bool Matches(AdminSettingView setting)
    {
        var text = _search.Trim();

        return new[] { setting.Label, setting.Description, setting.Key, setting.Group }
            .Any(field => field.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<AdminOutcome<AdminSettingView>> SaveAsync(AdminSettingView setting, JsonElement value)
    {
        var outcome = await ActAsync<AdminSettingsService, AdminSettingView>(
            AdminRoles.OwnerPolicy,
            service => service.UpdateAsync(setting.Key, value, Actor),
            saved => $"{saved.Label} saved{(saved.RestartPending ? "; it applies at the next start" : "")}.");

        Replace(outcome);

        return outcome;
    }

    private async Task<AdminOutcome<AdminSettingView>> ResetAsync(AdminSettingView setting)
    {
        var outcome = await ActAsync<AdminSettingsService, AdminSettingView>(
            AdminRoles.OwnerPolicy,
            service => service.ResetAsync(setting.Key, Actor),
            reset => $"{reset.Label} is back to its configuration file value.");

        Replace(outcome);

        return outcome;
    }

    private void Replace(AdminOutcome<AdminSettingView> outcome)
    {
        if (outcome.Value is not { } updated || _settings is null)
        {
            return;
        }

        var index = _settings.FindIndex(setting => setting.Key == updated.Key);
        if (index >= 0)
        {
            _settings[index] = updated;
        }

        StateHasChanged();
    }

    private async Task ShowHistoryAsync(AdminSettingView setting)
    {
        _historyOf = setting;
        _history = null;
        StateHasChanged();

        _history = await Services.RunAsync<AdminSettingsService, List<AdminAuditEntry>>(
            service => service.HistoryAsync(setting.Key, null, HistoryLimit));
    }

    private void CloseHistory()
    {
        _historyOf = null;
        _history = null;
    }
}
