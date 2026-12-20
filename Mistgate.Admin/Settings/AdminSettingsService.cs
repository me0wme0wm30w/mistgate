using System.Text.Json;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Outcomes;
using Mistgate.Domain.Admin;
using Mistgate.Game.Settings;

namespace Mistgate.Admin.Settings;

/// <summary>
/// The run-time settings in the admin panel: list / read with their metadata, change and reset (validated, stored,
/// applied live where possible, written to the audit log with the value before and after), and their history.
/// </summary>
public sealed class AdminSettingsService(
    GameSettingsRegistry registry,
    GameSettingsService settings,
    AdminAuditService audit)
{
    public IReadOnlyList<AdminSettingView> List() => registry.States().Select(AdminSettingView.From).ToList();

    public AdminSettingView? Get(string key) => registry.State(key) is { } state ? AdminSettingView.From(state) : null;

    public async Task<AdminOutcome<AdminSettingView>> UpdateAsync(string key, JsonElement value, string actor)
    {
        var change = await settings.SetAsync(key, value, actor);

        return await RecordAsync(change, AdminActions.SettingUpdate, actor);
    }

    /// <summary>Drop the operator's value: the configuration file value is in force again.</summary>
    public async Task<AdminOutcome<AdminSettingView>> ResetAsync(string key, string actor)
    {
        var change = await settings.ResetAsync(key);

        return await RecordAsync(change, AdminActions.SettingReset, actor);
    }

    /// <summary>Changes of one setting (or all settings when <paramref name="key"/> is null), newest first.</summary>
    public Task<List<AdminAuditEntry>> HistoryAsync(string? key, long? beforeId, int limit)
    {
        var target = key is null ? null : GameSettingCatalog.Find(key)?.Key ?? key;

        return audit.ListAsync(new AuditQuery("settings.", target, BeforeId: beforeId, Limit: limit));
    }

    private async Task<AdminOutcome<AdminSettingView>> RecordAsync(GameSettingChange change, string action, string actor)
    {
        if (!change.Succeeded)
        {
            return change.UnknownKey
                ? AdminOutcome<AdminSettingView>.NotFound(change.Error!)
                : AdminOutcome<AdminSettingView>.Invalid(change.Error!);
        }

        var before = change.Before!;
        var after = change.After!;
        var details = after.RestartPending ? "takes effect at the next start" : null;

        await audit.WriteAsync(
            actor,
            action,
            after.Definition.Key,
            (before.Override ?? before.File).GetRawText(),
            (after.Override ?? after.File).GetRawText(),
            details);

        return AdminOutcome<AdminSettingView>.Ok(AdminSettingView.From(after));
    }
}
