using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>
/// A graceful stop is not held up by an open admin panel tab: the panel's live connection (a WebSocket under
/// /admin/_blazor), including one a tab opens again while the game drains, is closed when the host stops instead of
/// the host waiting for it until its shutdown timeout.
/// </summary>
public sealed class AdminShutdownTests
{
    private const string Password = "a long enough password";

    /// <summary>
    /// How long the host waits for connections that hold it up before it gives up. Long, so a slow, busy machine never
    /// runs into it; a connection that holds the stop up does, which <see cref="SlowDrain.StopTimedOut"/> reports.
    /// </summary>
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan DrainTime = TimeSpan.FromSeconds(2);

    [GameDataFact]
    public async Task Panel_connections_open_or_reopened_during_the_drain_do_not_hold_up_the_stop()
    {
        var drain = new SlowDrain(DrainTime);
        var host = await AdminTestHost.StartAsync(host: builder =>
        {
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = ShutdownTimeout);
            builder.Services.AddSingleton<IHostedService>(drain);
        });
        var address = new Uri(host.App.Urls.First());
        var cookies = new CookieContainer();
        using var http = new HttpClient(new HttpClientHandler { CookieContainer = cookies }) { BaseAddress = address };
        await SignInAsync(http);
        using var openBefore = await OpenPanelConnectionAsync(http, cookies, address);

        // The stop path signals the stop first (the panel's connections are closed at once), the host then drains.
        host.Get<IHostApplicationLifetime>().StopApplication();

        // A panel tab reconnects at once when its connection is closed; before the web server stops it may get through.
        using var reopened = await TryOpenPanelConnectionAsync(http, cookies, address);
        await host.App.StopAsync();
        var timedOut = drain.StopTimedOut;
        await host.DisposeAsync();

        Assert.False(timedOut, "the stop waited for the shutdown timeout: a panel connection held the host up");
    }

    private static async Task SignInAsync(HttpClient http)
    {
        var setup = new { token = AdminTestHost.SetupToken, username = "owner", password = Password };
        Assert.Equal(HttpStatusCode.OK, (await http.PostAsJsonAsync("/admin/api/auth/setup", setup)).StatusCode);
        var login = new { username = "owner", password = Password };
        Assert.Equal(HttpStatusCode.OK, (await http.PostAsJsonAsync("/admin/api/auth/login", login)).StatusCode);
    }

    /// <summary>A reconnecting tab: the connection when the server still takes it, null when it is refused.</summary>
    private static async Task<ClientWebSocket?> TryOpenPanelConnectionAsync(HttpClient http, CookieContainer cookies, Uri address)
    {
        try
        {
            return await OpenPanelConnectionAsync(http, cookies, address);
        }
        catch (Exception exception) when (exception is HttpRequestException or WebSocketException
                                              or Xunit.Sdk.XunitException)
        {
            return null;
        }
    }

    /// <summary>The connection a panel tab keeps open: negotiate, then a WebSocket with the hub handshake done.</summary>
    private static async Task<ClientWebSocket> OpenPanelConnectionAsync(HttpClient http, CookieContainer cookies, Uri address)
    {
        var negotiate = await http.PostAsync("/admin/_blazor/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);
        var token = (await negotiate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("connectionToken").GetString();

        var socket = new ClientWebSocket();
        socket.Options.Cookies = cookies;
        await socket.ConnectAsync(new Uri($"ws://{address.Authority}/admin/_blazor?id={token}"), CancellationToken.None);
        var handshake = Encoding.UTF8.GetBytes("{\"protocol\":\"blazorpack\",\"version\":1}\u001e");
        await socket.SendAsync(handshake, WebSocketMessageType.Text, true, CancellationToken.None);

        var reply = new byte[64];
        var received = await socket.ReceiveAsync(reply, CancellationToken.None);
        Assert.Equal("{}\u001e", Encoding.UTF8.GetString(reply, 0, received.Count));

        return socket;
    }
}
