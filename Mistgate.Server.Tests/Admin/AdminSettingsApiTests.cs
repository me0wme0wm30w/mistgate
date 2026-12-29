using System.Net;
using Mistgate.Admin.Settings;
using Mistgate.Domain.Admin;
using Mistgate.Game.Settings;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>/admin/api/settings: metadata, live change, validation, restart-only changes, reset and history.</summary>
public sealed class AdminSettingsApiTests : IAsyncLifetime
{
    private AdminTestHost _host = null!;

    private AdminApiClient Owner => _host.Client;

    public async Task InitializeAsync()
    {
        _host = await AdminTestHost.StartAsync();
        await Owner.SetupOwnerAsync();
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [GameDataFact]
    public async Task The_list_carries_metadata_for_every_setting()
    {
        var settings = await Owner.GetJsonAsync<List<AdminSettingView>>("/admin/api/settings");

        Assert.Equal(GameSettingCatalog.All.Count, settings.Count);

        var expRate = settings.Single(setting => setting.Key == "ExpRatePercent");
        Assert.Equal(
            (SettingKind.Integer, SettingApply.Live, "%", 100),
            (expRate.Kind, expRate.Apply, expRate.Unit, expRate.Default.GetInt32()));
        Assert.Equal("Mistgate:ExpRatePercent", expRate.ConfigKey);

        var developer = settings.Where(setting => setting.Tier == SettingTier.Developer).Select(setting => setting.Key);
        Assert.Contains("Developer.GamemasterCommands", developer);
    }

    [GameDataFact]
    public async Task A_change_applies_live_and_is_in_the_history()
    {
        var response = await Owner.PutAsync("/admin/api/settings/ExpRatePercent", new { value = 300 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(300, (await AdminApiClient.ReadAsync<AdminSettingView>(response)).Effective.GetInt32());
        Assert.Equal(300, _host.Config.ExpRatePercent);

        var history = await Owner.GetJsonAsync<List<AdminAuditEntry>>("/admin/api/settings/ExpRatePercent/history");
        var entry = Assert.Single(history);
        Assert.Equal(("owner", "100", "300"), (entry.Actor, entry.OldValue, entry.NewValue));
    }

    [GameDataFact]
    public async Task Invalid_values_and_unknown_keys_are_refused()
    {
        var tooHigh = await Owner.PutAsync("/admin/api/settings/DailyResetHourUtc", new { value = 24 });
        var unknown = await Owner.PutAsync("/admin/api/settings/HttpPort", new { value = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Owner.GetAsync("/admin/api/settings/HttpPort")).StatusCode);
    }

    [GameDataFact]
    public async Task A_restart_setting_reports_the_pending_change()
    {
        var response = await Owner.PutAsync("/admin/api/settings/DailyResetHourUtc", new { value = 5 });
        var view = await AdminApiClient.ReadAsync<AdminSettingView>(response);

        Assert.True(view.RestartPending);
        Assert.Equal(0, view.Effective.GetInt32());
        Assert.Equal(5, view.Override!.Value.GetInt32());
        Assert.Equal(0, _host.Config.DailyResetHourUtc);
    }

    [GameDataFact]
    public async Task A_reset_returns_to_the_file_value()
    {
        await Owner.PutAsync("/admin/api/settings/Developer.GamemasterCommands", new { value = true });
        Assert.True(_host.Config.Developer.GamemasterCommands);

        var reset = await Owner.DeleteAsync("/admin/api/settings/Developer.GamemasterCommands");

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.False(_host.Config.Developer.GamemasterCommands);

        var all = await Owner.GetJsonAsync<List<AdminAuditEntry>>("/admin/api/settings/history");
        Assert.Equal(["settings.reset", "settings.update"], all.Select(entry => entry.Action));
    }
}
