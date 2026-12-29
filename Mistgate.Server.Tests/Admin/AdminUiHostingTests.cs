using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.TestHost;
using Mistgate.Domain.Admin;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>
/// The web panel in the HTTP pipeline: served under /admin to loopback clients only (unless remote access is allowed),
/// behind the same sign-in and role policies as the API, and its sign-in form starts a session.
/// </summary>
public sealed partial class AdminUiHostingTests : IAsyncLifetime
{
    private const string Remote = "203.0.113.7";

    private AdminTestHost _host = null!;

    public async Task InitializeAsync()
    {
        _host = await AdminTestHost.StartAsync();
        await _host.Client.SetupOwnerAsync();
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [GameDataFact]
    public async Task The_panel_answers_loopback_clients_and_sends_signed_out_ones_to_sign_in()
    {
        var anonymous = _host.NewClient();

        var home = await anonymous.GetAsync("/admin/");
        Assert.Equal(HttpStatusCode.Redirect, home.StatusCode);
        Assert.Equal("/admin/login?ReturnUrl=%2Fadmin%2F", home.Headers.Location?.PathAndQuery);

        var login = await anonymous.GetAsync("/admin/login");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var page = await login.Content.ReadAsStringAsync();
        Assert.Contains("<base href=\"/admin/\"", page);
        Assert.Contains("Sign in", page);

        var dashboard = await _host.Client.GetAsync("/admin/");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        Assert.Contains("Dashboard", await dashboard.Content.ReadAsStringAsync());
    }

    [GameDataFact]
    public async Task Remote_clients_get_nothing_unless_remote_access_is_allowed()
    {
        var remote = _host.NewClient();
        remote.RemoteAddress = Remote;

        Assert.Equal(HttpStatusCode.NotFound, (await remote.GetAsync("/admin/")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await remote.GetAsync("/admin/login")).StatusCode);

        _host.Config.Admin.AllowRemote = true;

        Assert.Equal(HttpStatusCode.OK, (await remote.GetAsync("/admin/login")).StatusCode);
    }

    [GameDataFact]
    public async Task Panel_pages_exist_only_under_admin_and_unknown_panel_paths_are_not_found()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _host.Client.GetAsync("/login")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _host.Client.GetAsync("/admin/no-such-page")).StatusCode);
    }

    [GameDataFact]
    public async Task A_page_beyond_the_role_sends_the_admin_to_the_notice()
    {
        var viewer = await _host.Client.CreateAndSignInAsync(_host, "watcher", AdminRole.Viewer);

        var admins = await viewer.GetAsync("/admin/admins");

        Assert.Equal(HttpStatusCode.Redirect, admins.StatusCode);
        Assert.StartsWith("/admin/denied", admins.Headers.Location?.PathAndQuery);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/admin/settings")).StatusCode);
    }

    [GameDataFact]
    public async Task The_sign_in_form_starts_a_session()
    {
        using var http = _host.App.GetTestClient();
        var form = await http.GetAsync("/admin/login");
        var cookies = CookiesOf(form);
        var token = FormToken().Match(await form.Content.ReadAsStringAsync()).Groups[1].Value;

        using var post = new HttpRequestMessage(HttpMethod.Post, "/admin/login?ReturnUrl=%2Fadmin%2Fsettings")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["_handler"] = "login",
                ["__RequestVerificationToken"] = token,
                ["Form.Username"] = "owner",
                ["Form.Password"] = AdminApiClient.Password,
            }),
        };
        post.Headers.Add("Cookie", cookies);
        var signedIn = await http.SendAsync(post);

        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        Assert.Equal("/admin/settings", signedIn.Headers.Location?.AbsolutePath);
        Assert.Contains(CookiesOf(signedIn).Split("; "), cookie => cookie.StartsWith("mistgate_admin="));
    }

    private static string CookiesOf(HttpResponseMessage response) =>
        string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(cookie => cookie.Split(';')[0]));

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex FormToken();
}
