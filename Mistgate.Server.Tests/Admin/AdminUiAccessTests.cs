using Bunit;
using Mistgate.Admin.Components;
using Mistgate.Admin.Components.Layout;
using Mistgate.Admin.Components.Pages.Maintenance;
using Mistgate.Admin.Components.Pages.Players;
using Mistgate.Admin.Components.Pages.Settings;
using Mistgate.Domain.Admin;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>
/// Who sees what in the web panel: signed-out visitors go to the sign-in page; viewers read every page but get no
/// action; gamemasters act on players; owner-only pages and buttons stay hidden from the other roles.
/// </summary>
public sealed class AdminUiAccessTests : IAsyncLifetime
{
    private AdminUiContext _ui = null!;

    public async Task InitializeAsync() => _ui = await AdminUiContext.StartAsync();

    public async Task DisposeAsync() => await _ui.DisposeAsync();

    [GameDataFact]
    public void A_signed_out_visitor_is_sent_to_the_sign_in_page()
    {
        _ui.Render<Routes>();

        Assert.Contains("login?ReturnUrl=", _ui.Navigation.Uri);
    }

    [GameDataFact]
    public void A_viewer_reads_the_settings_but_cannot_change_them()
    {
        _ui.SignIn("watcher", AdminRole.Viewer);

        var page = _ui.Render<SettingsPage>();

        Assert.Contains("Read-only", page.Markup);
        Assert.NotEmpty(page.FindAll(".setting-list .list-group-item"));
        Assert.Empty(page.Buttons("Save"));
        Assert.All(page.FindAll(".setting-editor input"), input => Assert.True(input.HasAttribute("disabled")));
    }

    [GameDataFact]
    public void A_viewer_gets_no_stop_button_and_no_admins_menu()
    {
        _ui.SignIn("watcher", AdminRole.Viewer);

        var maintenance = _ui.Render<MaintenancePage>();
        var menu = _ui.Render<NavMenu>();

        Assert.Empty(maintenance.Buttons("Stop the server"));
        Assert.Contains("Only owners can stop the server", maintenance.Markup);
        Assert.DoesNotContain("href=\"admins\"", menu.Markup);
    }

    [GameDataFact]
    public void An_owner_only_page_tells_other_roles_it_is_not_for_them()
    {
        _ui.SignIn("gm", AdminRole.Gamemaster);
        _ui.Navigation.NavigateTo("admins");

        var routes = _ui.Render<Routes>();

        Assert.Contains("Not available for your role", routes.Markup);
    }

    [GameDataFact]
    public async Task Player_actions_are_offered_to_gamemasters_only()
    {
        var characterId = await AdminUiData.CreateCharacterAsync(_ui.Host, "Watched");

        _ui.SignIn("watcher", AdminRole.Viewer);
        var asViewer = _ui.Render<PlayerDetailPage>(parameters => parameters.Add(page => page.CharacterId, characterId));
        asViewer.WaitForAssertion(() => Assert.Contains("Read-only", asViewer.Markup));
        Assert.Empty(asViewer.Buttons("Kick"));

        _ui.SignIn("gm", AdminRole.Gamemaster);
        var asGamemaster = _ui.Render<PlayerDetailPage>(parameters => parameters.Add(page => page.CharacterId, characterId));
        asGamemaster.WaitForAssertion(() => Assert.NotEmpty(asGamemaster.Buttons("Kick")));
    }
}
