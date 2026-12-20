using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Mistgate.Cluster;
using Mistgate.Config;
using Mistgate.Domain.Accounts;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Quests;
using Mistgate.Game.Cluster;
using Mistgate.Game.Runtime;
using Mistgate.GameData;
using Mistgate.GameData.Quests;
using Mistgate.Persistence;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// One isolated game server per test: the production service graph (<see cref="GameServiceRegistration"/>), a private
/// in-memory SQLite database built by the real migrations (one keep-alive connection holds it for the server's
/// lifetime), and the real game tables read in place from Mistgate.Server/GameData (loaded once per test run and shared: they are read-only).
/// <see cref="StartNodeAsync"/> builds one node of a cluster instead: several nodes share an in-process cluster hub
/// (standing in for Redis) and one named in-memory database (standing in for PostgreSQL).
/// </summary>
public sealed class TestServer : IAsyncDisposable
{
    private static readonly Lazy<GameTables> SharedData =
        new(() => new GameTables(NullLogger<GameTables>.Instance, SourceGameDataDir()));

    private static readonly Lazy<QuestTable> SharedQuests =
        new(() => new QuestTable(SharedData.Value, NullLogger<QuestTable>.Instance));

    /// <summary>Keeps the in-memory database alive; every DbContext opens its own connection to it.</summary>
    private readonly SqliteConnection _connection;

    /// <summary>Name of the in-memory database (a restarted server opens the same one).</summary>
    private readonly string _database;

    private TestServer(ServerConfig config, InProcessCluster? hub = null, string? database = null)
    {
        // A named shared-cache database, so work running in the background (e.g. the bag-full mail) gets its own
        // connection instead of sharing one with the request, like the real server.
        var name = database ?? $"server-{Guid.NewGuid():N}";
        _database = name;
        var connectionString = $"Data Source={name};Mode=Memory;Cache=Shared;Default Timeout=10";

        _connection = new SqliteConnection(connectionString);
        _connection.Open();

        var services = new ServiceCollection()
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning))
            .AddSingleton(Data)
            .AddSingleton(Quests)
            .AddSingleton<TimeProvider>(Clock);

        // Cluster entries (tickets, presence, leases) expire on a test clock too, never because a test ran slowly.
        hub ??= new InProcessCluster(Clock);
        services
            .AddSingleton(hub)
            .AddSingleton<IClusterStore>(hub)
            .AddSingleton<IClusterBus>(hub);

        services.AddGameServer(config);
        services.AddDbContext<GameDbContext>(options => options.UseSqlite(connectionString).AddInterceptors(SaveGate));

        Services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    /// <summary>Numbers the test characters of the whole run, so their names never clash (cluster nodes share a database).</summary>
    private static int _lastCharacterNumber;

    public static GameTables Data => SharedData.Value;

    /// <summary>
    /// The clock the server's periodic loops (monsters, buffs, regeneration, resets...) run on. It only moves when a test
    /// advances it, so no loop steps behind a test's back; tests step the loops themselves or advance this clock.
    /// </summary>
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public static QuestTable Quests => SharedQuests.Value;

    /// <summary>Holds the next save of any context of this server once armed (races between two requests).</summary>
    public SaveChangesGate SaveGate { get; } = new();

    public ServiceProvider Services { get; }

    public static async Task<TestServer> StartAsync(ServerConfig? config = null)
    {
        var server = new TestServer(config ?? new ServerConfig());
        await server.WithDbAsync(db => db.Database.MigrateAsync());

        return server;
    }

    /// <summary>
    /// One node of a test cluster: <paramref name="hub"/> is the cluster bus / store and <paramref name="database"/>
    /// the
    /// name of the in-memory database shared by every node built with it. The node joins the cluster (claims its
    /// worlds)
    /// before it is returned.
    /// </summary>
    public static async Task<TestServer> StartNodeAsync(ServerConfig config, InProcessCluster hub, string database)
    {
        var server = new TestServer(config, hub, database);
        await server.WithDbAsync(db => db.Database.MigrateAsync());
        await server.Services.GetRequiredService<ClusterNodeRegistry>().StartAsync(TimeSpan.Zero);

        return server;
    }

    /// <summary>
    /// A new server on this server's database, as after a restart: everything in memory starts empty, the database is
    /// the same. The caller disposes both servers.
    /// </summary>
    public async Task<TestServer> RestartAsync()
    {
        var restarted = new TestServer(Get<ServerConfig>(), database: _database);
        await restarted.WithDbAsync(db => db.Database.MigrateAsync());

        return restarted;
    }

    /// <summary>
    /// Save this server's runtime state, start a server on the same database and restore it there, as a graceful
    /// restart does.
    /// </summary>
    public async Task<TestServer> SaveAndRestartAsync()
    {
        await Get<RuntimeStateRegistry>().SaveAllAsync(DateTime.UtcNow);

        var restarted = await RestartAsync();
        await restarted.Get<RuntimeStateRegistry>().RestoreAllAsync(DateTime.UtcNow);

        return restarted;
    }

    public T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    /// <summary>Run <paramref name="work"/> on a fresh DbContext (its own scope, like one packet).</summary>
    public async Task<T> WithDbAsync<T>(Func<GameDbContext, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();

        return await work(scope.ServiceProvider.GetRequiredService<GameDbContext>());
    }

    public Task WithDbAsync(Func<GameDbContext, Task> work)
    {
        return WithDbAsync(async db =>
        {
            await work(db);

            return true;
        });
    }

    /// <summary>A character on a new account; <paramref name="classId"/> 1 = Warrior.</summary>
    public Task<long> CreateCharacterAsync(int classId = 1, int level = 1, long exp = 0)
    {
        return WithDbAsync(async db =>
        {
            // A unique login and name, so one database can hold several test characters.
            var key = $"test:{Guid.NewGuid():N}";
            var account = new Account { Login = key, PlayerKey = key };
            var character = new Character
            {
                Account = account,
                Name = $"T{Interlocked.Increment(ref _lastCharacterNumber)}",
                ClassId = classId,
                Level = level,
                Exp = exp,
            };

            db.Characters.Add(character);
            await db.SaveChangesAsync();

            return character.Id;
        });
    }

    public Task<Character> CharacterAsync(long id)
    {
        return WithDbAsync(db => db.Characters.AsNoTracking().SingleAsync(character => character.Id == id));
    }

    /// <summary>Give a character a main/side quest at a cumulative count (see QuestDef: count over all rows).</summary>
    public Task AddQuestAsync(long characterId, int questIndex, QuestState state = QuestState.InProgress, int count = 0)
    {
        return WithDbAsync(db =>
        {
            db.Quests.Add(new CharacterQuest
            {
                CharacterId = characterId,
                QuestIndex = questIndex,
                State = state,
                CurrentCount = count,
                QuestType = Quests.Get(questIndex)?.QuestType ?? QuestTable.MainQuestType,
            });

            return db.SaveChangesAsync();
        });
    }

    public Task<CharacterQuest?> QuestAsync(long characterId, int questIndex)
    {
        return WithDbAsync(db => db.Quests
            .AsNoTracking()
            .SingleOrDefaultAsync(quest => quest.CharacterId == characterId && quest.QuestIndex == questIndex));
    }

    /// <summary>A client connection already logged in as <paramref name="characterId"/>.</summary>
    public TestClient Connect(long characterId) => new(this, characterId);

    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        SqliteConnection.ClearPool(_connection);
        await _connection.DisposeAsync();
    }

    /// <summary>Mistgate.Server/GameData in the source tree (stamped into the test assembly by the project file).</summary>
    private static string SourceGameDataDir()
    {
        var metadata = typeof(TestServer).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "GameDataDir");

        return metadata.Value ?? throw new InvalidOperationException("GameDataDir assembly metadata missing");
    }
}
