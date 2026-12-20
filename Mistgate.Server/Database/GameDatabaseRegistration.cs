using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Persistence;
using Mistgate.Persistence.Postgres;

namespace Mistgate.Server.Database;

/// <summary>
/// GameDbContext on the configured engine (Mistgate:DatabaseProvider). Each engine has its own migrations set, applied on
/// startup by Database.MigrateAsync: SQLite from Mistgate.Persistence/Migrations, PostgreSQL from
/// Mistgate.Persistence.Postgres/Migrations.
/// </summary>
public static class GameDatabaseRegistration
{
    public static IServiceCollection AddGameDatabase(this IServiceCollection services, ServerConfig config)
    {
        if (config.DatabaseProvider == DatabaseProvider.Postgres)
        {
            var connectionString = PostgresDatabase.ConnectionString(config);
            PostgresDatabase.UseLegacyTimestamps();

            return services.AddDbContext<GameDbContext>(options => PostgresDatabase.Configure(options, connectionString));
        }

        return services.AddDbContext<GameDbContext>(options => options.UseSqlite(config.ConnectionString));
    }
}
