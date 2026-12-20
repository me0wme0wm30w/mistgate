using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Mistgate.Persistence;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// A migrated SQLite database in a temporary file, in WAL mode: like a server database, a query in progress keeps its
/// snapshot while another context writes. Every <see cref="NewContext"/> opens its own connection.
/// </summary>
public sealed class ScratchDatabase : IAsyncDisposable
{
    private readonly string _path;

    private ScratchDatabase(string path) => _path = path;

    private string ConnectionString => $"Data Source={_path};Pooling=False;Default Timeout=10";

    public static async Task<ScratchDatabase> CreateAsync()
    {
        var database = new ScratchDatabase(Path.Combine(Path.GetTempPath(), $"mistgate-scratch-{Guid.NewGuid():N}.db"));

        await using var db = database.NewContext();
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");

        return database;
    }

    public GameDbContext NewContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<GameDbContext>()
            .UseSqlite(ConnectionString)
            .AddInterceptors(interceptors)
            .Options;

        return new GameDbContext(options);
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();

        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            File.Delete(_path + suffix);
        }

        return ValueTask.CompletedTask;
    }
}
