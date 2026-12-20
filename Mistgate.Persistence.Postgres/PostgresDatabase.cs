using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Mistgate.Config;
using Npgsql;

namespace Mistgate.Persistence.Postgres;

/// <summary>
/// GameDbContext options for PostgreSQL (ServerConfig.DatabaseProvider = Postgres).
/// <list type="bullet">
/// <item>Migrations come from this assembly (Migrations/), not from Mistgate.Persistence (SQLite).</item>
/// <item>DateTime keeps the SQLite semantics: "timestamp without time zone", any DateTimeKind accepted (Npgsql legacy
/// timestamp behaviour). The game writes UTC values everywhere; this only avoids Npgsql rejecting an Unspecified kind.</item>
/// <item>The SQLite "NOCASE" collation of character names is created as a case-insensitive ICU collation
/// (<see cref="PostgresModelCustomizer"/>).</item>
/// </list>
/// </summary>
public static class PostgresDatabase
{
    private const string LegacyTimestampSwitch = "Npgsql.EnableLegacyTimestampBehavior";

    /// <summary>Process-wide Npgsql switch; must run before the first Npgsql type mapping is built.</summary>
    public static void UseLegacyTimestamps() => AppContext.SetSwitch(LegacyTimestampSwitch, true);

    /// <summary>
    /// <see cref="ServerConfig.ConnectionString"/> with the password from <see cref="ServerConfig.DatabasePasswordFile"/>
    /// when one is set.
    /// </summary>
    public static string ConnectionString(ServerConfig config)
    {
        var builder = new NpgsqlConnectionStringBuilder(config.ConnectionString);
        if (string.IsNullOrEmpty(builder.Host))
        {
            throw new InvalidOperationException(
                "Mistgate:DatabaseProvider is Postgres: set Mistgate:ConnectionString to a PostgreSQL connection string "
                + "(Host=...;Database=...;Username=...)");
        }

        if (!string.IsNullOrEmpty(config.DatabasePasswordFile))
        {
            builder.Password = File.ReadAllText(config.DatabasePasswordFile).TrimEnd('\r', '\n');
        }

        return builder.ConnectionString;
    }

    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, string connectionString)
    {
        UseLegacyTimestamps();

        var migrationsAssembly = typeof(PostgresDatabase).Assembly.GetName().Name;
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(migrationsAssembly))
            .ReplaceService<IModelCustomizer, PostgresModelCustomizer>();

        return options;
    }

    public static DbContextOptions<GameDbContext> Options(string connectionString)
    {
        var builder = new DbContextOptionsBuilder<GameDbContext>();
        Configure(builder, connectionString);

        return builder.Options;
    }
}
