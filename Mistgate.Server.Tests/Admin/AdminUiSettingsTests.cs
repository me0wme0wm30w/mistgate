using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Components.Pages.Settings;
using Mistgate.Admin.Settings;
using Mistgate.Domain.Admin;
using Mistgate.Game.Settings;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>The settings page: grouped like the catalog, and its save / reset go through the settings service.</summary>
public sealed class AdminUiSettingsTests : IAsyncLifetime
{
    private AdminUiContext _ui = null!;

    public async Task InitializeAsync()
    {
        _ui = await AdminUiContext.StartAsync();
        _ui.SignIn("owner", AdminRole.Owner);
    }

    public async Task DisposeAsync() => await _ui.DisposeAsync();

    [GameDataFact]
    public void Every_group_of_the_catalog_is_listed_and_the_first_one_is_shown()
    {
        var page = _ui.Render<SettingsPage>();

        var groups = GameSettingCatalog.All.Select(setting => setting.Group).Distinct().ToList();
        var listed = page.FindAll(".list-group-item-action span.flex-grow-1").Select(group => group.TextContent).ToList();

        Assert.Equal(groups, listed);
        Assert.NotNull(page.Find("#row-ExpRatePercent"));
    }

    [GameDataFact]
    public async Task Saving_stores_the_value_through_the_service_and_reset_removes_it()
    {
        var page = _ui.Render<SettingsPage>();

        await page.Find("#setting-ExpRatePercent").InputAsync(new() { Value = "250" });
        await page.Find("#row-ExpRatePercent").ButtonIn("Save").ClickAsync(new());

        Assert.Equal(250, (await SettingAsync("ExpRatePercent")).Override?.GetInt32());
        var history = await _ui.Host.InScopeAsync(services =>
            services.GetRequiredService<AdminAuditService>().ListAsync(new AuditQuery("settings.", "ExpRatePercent")));
        Assert.Equal("owner", Assert.Single(history).Actor);

        await page.Find("#row-ExpRatePercent").ButtonIn("Reset to default").ClickAsync(new());

        Assert.Null((await SettingAsync("ExpRatePercent")).Override);
    }

    [GameDataFact]
    public async Task A_value_the_service_refuses_shows_its_reason_and_is_not_stored()
    {
        var page = _ui.Render<SettingsPage>();

        await page.Find("#setting-ExpRatePercent").InputAsync(new() { Value = "100001" });
        await page.Find("#row-ExpRatePercent").ButtonIn("Save").ClickAsync(new());

        Assert.NotEmpty(page.Find("#row-ExpRatePercent .invalid-feedback").TextContent.Trim());
        Assert.Null((await SettingAsync("ExpRatePercent")).Override);
    }

    private Task<AdminSettingView> SettingAsync(string key) =>
        _ui.Host.InScopeAsync(services => Task.FromResult(services.GetRequiredService<AdminSettingsService>().Get(key)!));
}
