using System.Net;
using Microsoft.Extensions.Hosting;
using Mistgate.Admin.Maintenance;
using Mistgate.Admin.Security;
using Mistgate.Domain.Admin;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>
/// Who reaches /admin: loopback clients only unless remote access is allowed, nobody while the panel is disabled,
/// except the local stop path, which takes the stop token from loopback clients only.
/// </summary>
public sealed class AdminGateTests
{
    private const string Remote = "203.0.113.7";

    [GameDataFact]
    public async Task Remote_clients_get_nothing_unless_remote_access_is_allowed()
    {
        await using var host = await AdminTestHost.StartAsync();
        var remote = host.NewClient();
        remote.RemoteAddress = Remote;

        Assert.Equal(HttpStatusCode.NotFound, (await remote.GetAsync("/admin/api/auth/setup")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync("/admin/api/auth/setup")).StatusCode);

        host.Config.Admin.AllowRemote = true;

        Assert.Equal(HttpStatusCode.OK, (await remote.GetAsync("/admin/api/auth/setup")).StatusCode);
    }

    [GameDataFact]
    public async Task A_disabled_panel_serves_only_the_local_stop_path()
    {
        await using var host = await AdminTestHost.StartAsync(config => config.Admin.Enabled = false);

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/admin/api/auth/setup")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/admin/api/openapi/admin.json")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.PostAsync("/admin/api/maintenance/stop")).StatusCode);
    }

    [GameDataFact]
    public async Task The_stop_token_stops_the_server_from_this_machine_only()
    {
        await using var host = await AdminTestHost.StartAsync(config => config.Admin.AllowRemote = true);
        var token = await File.ReadAllTextAsync(host.Get<AdminStopToken>().FilePath);
        var remote = host.NewClient();
        remote.RemoteAddress = Remote;

        var fromRemote = await remote.PostWithHeaderAsync(AdminAuthentication.StopPath, AdminAuthentication.StopTokenHeader, token);
        var wrongToken = await host.Client.PostWithHeaderAsync(AdminAuthentication.StopPath, AdminAuthentication.StopTokenHeader, "x");
        Assert.Equal(HttpStatusCode.Unauthorized, fromRemote.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongToken.StatusCode);
        Assert.False(host.Get<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);

        var stop = await host.Client.PostWithHeaderAsync(AdminAuthentication.StopPath, AdminAuthentication.StopTokenHeader, token);

        Assert.Equal(HttpStatusCode.Accepted, stop.StatusCode);
        Assert.True((await AdminApiClient.ReadAsync<AdminMaintenanceView>(stop)).Stopping);
        Assert.True(host.Get<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);
    }

    [GameDataFact]
    public async Task Failed_sign_ins_do_not_lock_out_the_stop_path()
    {
        await using var host = await AdminTestHost.StartAsync();
        await host.Client.SetupOwnerAsync();
        var token = await File.ReadAllTextAsync(host.Get<AdminStopToken>().FilePath);

        for (var attempt = 0; attempt <= host.Config.Admin.LoginAttemptsPerMinute; attempt++)
        {
            await host.NewClient().LoginAsync("owner", "guess " + attempt);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await host.NewClient().LoginAsync("owner")).StatusCode);

        var stop = await host.Client.PostWithHeaderAsync(AdminAuthentication.StopPath, AdminAuthentication.StopTokenHeader, token);

        Assert.Equal(HttpStatusCode.Accepted, stop.StatusCode);
    }

    [GameDataFact]
    public async Task A_signed_in_owner_may_stop_but_a_gamemaster_may_not()
    {
        await using var host = await AdminTestHost.StartAsync();
        await host.Client.SetupOwnerAsync();
        var gamemaster = await host.Client.CreateAndSignInAsync(host, "gm-stop", AdminRole.Gamemaster);

        Assert.Equal(HttpStatusCode.Unauthorized, (await gamemaster.PostAsync(AdminAuthentication.StopPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await host.Client.PostAsync(AdminAuthentication.StopPath)).StatusCode);
    }
}
