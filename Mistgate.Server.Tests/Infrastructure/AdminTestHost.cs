using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mistgate.Admin;
using Mistgate.Admin.Components.Hosting;
using Mistgate.Config;
using Mistgate.Game.Settings;
using Mistgate.Persistence;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// The HTTP host with the admin panel, in memory: the production service graph, the admin services, web panel and
/// pipeline, a private in-memory SQLite database and the shared game tables. <see cref="Client"/> starts signed out.
/// </summary>
public sealed class AdminTestHost : IAsyncDisposable
{
    public const string SetupToken = "setup-token-for-tests";

    private readonly SqliteConnection _connection;
    private readonly string _stopTokenPath;
    private AdminApiClient? _client;

    private AdminTestHost(WebApplication app, SqliteConnection connection, string stopTokenPath, ServerConfig config)
    {
        App = app;
        _connection = connection;
        _stopTokenPath = stopTokenPath;
        Config = config;
    }

    public WebApplication App { get; }

    public ServerConfig Config { get; }

    /// <summary>A client of the in-memory server (not available on a host that runs on real sockets).</summary>
    public AdminApiClient Client => _client ??= new AdminApiClient(App.GetTestClient());

    public IServiceProvider Services => App.Services;

    /// <summary>
    /// Start the host; <paramref name="endpoints"/> maps more of the server's HTTP endpoints next to the admin ones (e.g.
    /// the account endpoints under /auth), <paramref name="middleware"/> adds middleware in front of all of them and
    /// <paramref name="host"/> changes the host before it is built (e.g. real sockets instead of the in-memory server).
    /// </summary>
    public static async Task<AdminTestHost> StartAsync(
        Action<ServerConfig>? configure = null,
        Action<IEndpointRouteBuilder>? endpoints = null,
        Action<WebApplication>? middleware = null,
        Action<WebApplicationBuilder>? host = null)
    {
        var stopTokenPath = Path.Combine(Path.GetTempPath(), $"mistgate-test-{Guid.NewGuid():N}.stop-token");
        var config = new ServerConfig { Admin = { Enabled = true, SetupToken = SetupToken, StopTokenPath = stopTokenPath } };
        configure?.Invoke(config);

        var connectionString = $"Data Source=admin-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Default Timeout=10";
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services
            .AddSingleton(TestServer.Data)
            .AddSingleton(TestServer.Quests)
            .AddSingleton<IStartupFilter, RemoteAddressStartupFilter>()
            .AddGameServer(config)
            .AddDbContext<GameDbContext>(options => options.UseSqlite(connectionString))
            .AddAdmin(config);
        host?.Invoke(builder);

        if (config.Admin.Enabled)
        {
            builder.Services.AddAdminUi();
        }

        var app = builder.Build();
        middleware?.Invoke(app);

        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<GameDbContext>().Database.MigrateAsync();
            await scope.ServiceProvider.GetRequiredService<GameSettingsService>().LoadAsync();
        }

        if (config.Admin.Enabled)
        {
            app.UseAdminUi();
        }

        app.UseAdmin();
        app.MapAdmin(config);
        endpoints?.Invoke(app);

        if (config.Admin.Enabled)
        {
            app.MapAdminUi();
        }

        await app.StartAsync();

        return new AdminTestHost(app, connection, stopTokenPath, config);
    }

    public T Get<T>() where T : notnull => App.Services.GetRequiredService<T>();

    /// <summary>A second client of the same host (its own cookie).</summary>
    public AdminApiClient NewClient() => new(App.GetTestClient());

    /// <summary>Run <paramref name="work"/> in a scope of its own (one request's services).</summary>
    public async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = App.Services.CreateAsyncScope();

        return await work(scope.ServiceProvider);
    }

    public Task<T> WithDbAsync<T>(Func<GameDbContext, Task<T>> work) =>
        InScopeAsync(services => work(services.GetRequiredService<GameDbContext>()));

    public async ValueTask DisposeAsync()
    {
        await App.StopAsync();
        await App.DisposeAsync();
        SqliteConnection.ClearPool(_connection);
        await _connection.DisposeAsync();

        if (File.Exists(_stopTokenPath))
        {
            File.Delete(_stopTokenPath);
        }
    }
}
