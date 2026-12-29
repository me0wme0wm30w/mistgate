using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Domain.Admin;
using Mistgate.Persistence;
using Mistgate.Persistence.Postgres;

namespace Mistgate.Server.Readiness;

/// <summary>Whether an admin account exists, for the startup checklist (only asked while the admin panel is on).</summary>
public static class AdminAccountProbe
{
    /// <summary>In the running server (after the migrations); null when the panel is off.</summary>
    public static async Task<bool?> ExistsAsync(IServiceProvider services, ServerConfig config)
    {
        if (!config.Admin.Enabled)
        {
            return null;
        }

        await using var scope = services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<GameDbContext>().Set<AdminAccount>().AnyAsync();
    }

    /// <summary>
    /// Without a running server (the check command): reads the configured database without changing it. A SQLite file
    /// that does not exist yet holds no account; null when the panel is off or the database cannot be read.
    /// </summary>
    public static async Task<bool?> ExistsOfflineAsync(ServerConfig config)
    {
        if (!config.Admin.Enabled)
        {
            return null;
        }

        try
        {
            if (config.DatabaseProvider == DatabaseProvider.Postgres)
            {
                await using var postgres = new GameDbContext(PostgresDatabase.Options(PostgresDatabase.ConnectionString(config)));

                return await postgres.Set<AdminAccount>().AnyAsync();
            }

            var connection = new SqliteConnectionStringBuilder(config.ConnectionString);
            if (!File.Exists(Path.GetFullPath(connection.DataSource)))
            {
                return false;
            }

            connection.Mode = SqliteOpenMode.ReadOnly;
            var options = new DbContextOptionsBuilder<GameDbContext>().UseSqlite(connection.ToString()).Options;
            await using var sqlite = new GameDbContext(options);

            return await sqlite.Set<AdminAccount>().AnyAsync();
        }
        catch (Exception)
        {
            // no database yet, no admin tables yet (never migrated), or unreachable: unknown
            return null;
        }
    }
}
