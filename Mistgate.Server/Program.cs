using Microsoft.EntityFrameworkCore;
using Mistgate.Admin;
using Mistgate.Admin.Components.Hosting;
using Mistgate.Config;
using Mistgate.Game.Bosses;
using Mistgate.Game.Cluster;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Instances;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Runtime;
using Mistgate.Game.Settings;
using Mistgate.GameData.Quests;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Server;
using Mistgate.Server.Cluster;
using Mistgate.Server.Database;
using Mistgate.Server.Harvest;
using Mistgate.Server.Http;
using Mistgate.Server.Lifecycle;
using Mistgate.Server.Readiness;
using Mistgate.Server.Setup;
using Mistgate.Updater;

if (args.FirstOrDefault() is "--help" or "-h" or "help")
{
    PrintUsage();
    return 0;
}

if (args.FirstOrDefault() is "--guide" or "--docs")
{
    return PrintGuide();
}

// One-shot tool: move an existing SQLite save into PostgreSQL (see DEPLOY.md), then exit.
if (args.FirstOrDefault() == SqliteImportCommand.Name)
{
    return await SqliteImportCommand.RunAsync(args[1..]);
}

// One-shot tools: print the startup checklist (exit 1 when not ready), set up against an installed client, or download the
// game data of the live game (docs/setup.md).
if (args.FirstOrDefault() == CheckCommand.Name)
{
    return await CheckCommand.RunAsync(args[1..]);
}

if (args.FirstOrDefault() == SetupCommand.Name)
{
    return await SetupCommand.RunAsync(args[1..]);
}

if (args.FirstOrDefault() == HarvestCommand.Name)
{
    return await HarvestCommand.RunAsync(args[1..]);
}

var builder = WebApplication.CreateBuilder(args);

// Operator values that must not live in the repository (client versions, the content CDN, secrets): appsettings.local.json
builder.Configuration.AddJsonFile(OperatorConfiguration.LocalFileName, optional: true, reloadOnChange: false);
builder.Configuration.AddEnvironmentVariables();

var config = builder.Configuration.GetSection("Mistgate").Get<ServerConfig>() ?? new ServerConfig();

// Cluster settings (Mistgate:Cluster): a single node always passes; a cluster needs PostgreSQL, a shared auth.secret
// and Redis.
var clusterErrors = ClusterValidation.Errors(config);
foreach (var error in clusterErrors)
{
    Console.Error.WriteLine($"config error: {error}");
}

if (clusterErrors.Count > 0)
{
    return 1;
}

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "HH:mm:ss.fff ";
});
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
builder.WebHost.UseUrls($"http://0.0.0.0:{config.HttpPort}");

// Cluster transport (Redis + heartbeat) when Mistgate:Cluster:Mode is Redis; otherwise AddGameServer keeps everything
// in this process.
builder.Services.AddClusterTransport(config);

// Game data, domain services (scoped) and shared in-memory game state (singletons): see GameServiceRegistration.
builder.Services.AddGameServer(config);

// Persistence (scoped DbContext: one per packet / per HTTP request) on the configured engine (Mistgate:DatabaseProvider).
builder.Services.AddGameDatabase(config);

// Client data updater (Mistgate:Updater, off by default): run right after Build, before anything reads GameData.
builder.Services.AddGameDataUpdater(config.Updater, OperatorConfiguration.GameDataDir);

// Restarts without loss (Mistgate:RuntimeState): periodic snapshots of the live game state and the graceful stop (drain).
builder.Services.AddRuntimeStateHost(config);

// Operator panel (Mistgate:Admin, off by default) and the local graceful-stop path deploy scripts use.
builder.Services.AddAdmin(config);

// Its web panel under /admin (server-rendered Razor components and their static files), only while the panel is on.
if (config.Admin.Enabled)
{
    builder.Services.AddAdminUi();
    builder.WebHost.UseStaticWebAssets();
}

// Game protocol: one [Packet] handler class per client request.
var catalog = new HandlerCatalog(typeof(GameServiceRegistration).Assembly);
builder.Services.AddSingleton(catalog);

// The gateway fronts lobby / game / world / chat on one socket.
AddPacketListener(builder.Services, Listener.Front, catalog.Front, config.FrontPort);
AddPacketListener(builder.Services, Listener.Gateway, catalog.Gateway, config.GatewayPort);

var app = builder.Build();
var log = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Mistgate");

// Follow the live game's tables / navmesh and announce the installed client version; never stops the boot.
await app.Services.GetRequiredService<GameDataUpdater>().RunAtBootAsync(config);

// Schema: the migrations of the configured engine; one node at a time in a cluster.
await using (var scope = app.Services.CreateAsyncScope())
{
    await ClusterMigrationLock.RunAsync(
        app.Services,
        () => scope.ServiceProvider.GetRequiredService<GameDbContext>().Database.MigrateAsync());
}

log.LogInformation("database: {Provider}", config.DatabaseProvider);

// Startup checklist: what the operator still has to supply (game data, client settings, updater inputs, first admin).
var readiness = ReadinessCheck.Run(new ReadinessContext(
    config,
    OperatorConfiguration.GameDataDir,
    await AdminAccountProbe.ExistsAsync(app.Services, config)));
ReadinessReport.Log(readiness, log);
if (!ReadinessReport.CanStart(readiness))
{
    log.LogCritical("startup stopped: fix the items above (\"Mistgate.Server check\" lists them again)");
    return 1;
}

// Operator settings stored from the admin panel, laid over the configuration files before anything reads them.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<GameSettingsService>().LoadAsync();
}

// Warm up the big lazy-loaded tables before players arrive (otherwise the first world entry takes seconds).
WarmUpTables(app.Services, log);

LogStartupSummary(app.Services, config, catalog, log);

// Live game state saved by the previous run (bosses, battles, instances, drops...), before the clock and the ports start.
await app.Services.GetRequiredService<RuntimeStateRegistry>().RestoreAllAsync(DateTime.UtcNow);

// World / event bosses appear on their schedule whether or not anyone is online.
app.Services.GetRequiredService<WorldBossSpawnRegistry>().Start();

// Dead Valley season ranking rewards are mailed when a season ends, whether or not anyone is online.
app.Services.GetRequiredService<DeadValleySeasonRegistry>().Start();

// Dead Valley fighters away when their battle ended are finished on their own clock.
app.Services.GetRequiredService<DeadValleyBattleEndRegistry>().Start();

// Bounties on the wanted list run out on their own clock and refund their registrants.
app.Services.GetRequiredService<WantedExpiryRegistry>().Start();

// Dungeon instances run out, finish and close on their own clock (restored ones included).
app.Services.GetRequiredService<InstanceClockRegistry>().Start();

app.UseRequestLogging(app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Http"));
if (config.Admin.Enabled)
{
    app.UseAdminUi();
}

app.UseAdmin();
log.LogInformation("http: {Count} endpoint classes", app.MapEndpoints());
log.LogInformation("admin: {Groups} API groups (panel {State})", app.MapAdmin(config), config.Admin.Enabled ? "on" : "off");
if (config.Admin.Enabled)
{
    app.MapAdminUi();
}

app.Run();

return 0;

static void AddPacketListener(
    IServiceCollection services,
    Listener listener,
    IReadOnlyDictionary<ushort, Type> handlers,
    int port)
{
    var name = listener.ToString();

    services.AddSingleton<IHostedService>(provider =>
    {
        var listenerLog = provider.GetRequiredService<ILoggerFactory>().CreateLogger(name);
        var scopes = provider.GetRequiredService<IServiceScopeFactory>();
        var router = new PacketRouter(name, handlers, scopes, listenerLog, requiresAuth: listener == Listener.Gateway);
        var cipherKey = provider.GetRequiredService<PacketCipherKey>();

        return new TcpListenerService(name, port, router, cipherKey, listenerLog);
    });
}

static void WarmUpTables(IServiceProvider services, ILogger log)
{
    var stopwatch = System.Diagnostics.Stopwatch.StartNew();

    _ = services.GetRequiredService<QuestTable>();
    _ = services.GetRequiredService<MonsterDataRegistry>().AllSpawns.Count();

    log.LogInformation("warm-up: quest + monster spawn tables loaded in {Ms} ms", stopwatch.ElapsedMilliseconds);
}

static void LogStartupSummary(IServiceProvider services, ServerConfig serverConfig, HandlerCatalog catalog, ILogger log)
{
    log.LogInformation(
        "packet map: {Packets} ids, {Messages} with message; handlers: {Front} front, {Gateway} gateway",
        PacketRegistry.PacketCount,
        PacketRegistry.MessageCount,
        catalog.Front.Count,
        catalog.Gateway.Count);

    foreach (var problem in catalog.Problems)
    {
        log.LogError("handler problem: {Problem}", problem);
    }

    log.LogInformation(
        "public host {Host}  http:{Http} front:{Front} gateway:{Gateway}",
        serverConfig.PublicHost,
        serverConfig.HttpPort,
        serverConfig.FrontPort,
        serverConfig.GatewayPort);

    if (serverConfig.Cluster.Mode == ClusterMode.Single)
    {
        return;
    }

    var hostedWorlds = serverConfig.Cluster.HostedWorlds.Count == 0
        ? "all"
        : string.Join(",", serverConfig.Cluster.HostedWorlds);
    log.LogInformation(
        "cluster: {Mode}, node {Node}, worlds {Worlds}, cross-server {Cross}",
        serverConfig.Cluster.Mode,
        services.GetRequiredService<ClusterTopologyRegistry>().NodeId,
        hostedWorlds,
        serverConfig.Cluster.HostsCrossServer);
}

static void PrintUsage()
{
    Console.WriteLine("Usage: Mistgate.Server [command] [options]");
    Console.WriteLine();
    Console.WriteLine("Commands:");
    Console.WriteLine("  (none)         Start the Mistgate server");
    Console.WriteLine("  setup          Configure appsettings.local.json, fetch game data, and point client");
    Console.WriteLine("  check          Verify readiness checklist without starting the server");
    Console.WriteLine("  harvest        Download/rebuild game tables and navmesh from configured client");
    Console.WriteLine("  import-sqlite  Migrate an existing SQLite database into PostgreSQL");
    Console.WriteLine("  --guide        Print the full setup guide in the terminal");
    Console.WriteLine();
    Console.WriteLine("Quick start:");
    Console.WriteLine("  Mistgate.Server setup --client <client folder> --pak-key-file <key file> --point-client");
    Console.WriteLine("  Mistgate.Server");
}

static int PrintGuide()
{
    using var stream = typeof(Program).Assembly.GetManifestResourceStream("Mistgate.Server.setup.md");
    if (stream is null) { Console.WriteLine("Setup guide resource not found."); return 1; }
    using var reader = new StreamReader(stream);
    Console.WriteLine(reader.ReadToEnd());
    return 0;
}
