namespace Mistgate.Config;

/// <summary>
/// Database engine behind GameDbContext (ServerConfig.DatabaseProvider, config key Mistgate:DatabaseProvider).
/// </summary>
public enum DatabaseProvider
{
    /// <summary>Single SQLite file; migrations in Mistgate.Persistence/Migrations.</summary>
    Sqlite,

    /// <summary>PostgreSQL server; migrations in Mistgate.Persistence.Postgres/Migrations.</summary>
    Postgres,
}
