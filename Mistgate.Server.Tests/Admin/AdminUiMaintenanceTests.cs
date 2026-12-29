using Bunit;
using Microsoft.Extensions.Hosting;
using Mistgate.Admin.Components.Pages.Maintenance;
using Mistgate.Domain.Admin;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>The graceful stop from the panel needs the owner to type the confirmation phrase.</summary>
public sealed class AdminUiMaintenanceTests : IAsyncLifetime
{
    private AdminUiContext _ui = null!;

    public async Task InitializeAsync()
    {
        _ui = await AdminUiContext.StartAsync();
        _ui.SignIn("owner", AdminRole.Owner);
    }

    public async Task DisposeAsync() => await _ui.DisposeAsync();

    [GameDataFact]
    public async Task The_stop_needs_the_typed_phrase()
    {
        var page = _ui.Render<MaintenancePage>();
        var lifetime = _ui.Host.Get<IHostApplicationLifetime>();

        await page.Button("Stop the server").ClickAsync(new());
        var confirm = page.Find(".modal-footer").ButtonIn("Stop the server");
        Assert.True(confirm.HasAttribute("disabled"));

        await page.Find("#confirm-phrase").InputAsync(new() { Value = "stop" });
        Assert.True(page.Find(".modal-footer").ButtonIn("Stop the server").HasAttribute("disabled"));
        Assert.False(lifetime.ApplicationStopping.IsCancellationRequested);

        await page.Find("#confirm-phrase").InputAsync(new() { Value = MaintenancePage.ConfirmPhrase });
        await page.Find(".modal-footer").ButtonIn("Stop the server").ClickAsync(new());

        Assert.True(lifetime.ApplicationStopping.IsCancellationRequested);
    }
}
