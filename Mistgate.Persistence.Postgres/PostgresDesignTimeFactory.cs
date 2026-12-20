using Microsoft.EntityFrameworkCore.Design;

namespace Mistgate.Persistence.Postgres;

/// <summary>
/// Used by dotnet-ef with this project as both target and startup project (migrations add / has-pending-model-changes).
/// Design time only: generating a migration never connects, so the connection string is a placeholder.
/// </summary>
public sealed class PostgresDesignTimeFactory : IDesignTimeDbContextFactory<GameDbContext>
{
    private const string PlaceholderConnection = "Host=localhost;Database=mistgate;Username=mistgate";

    public GameDbContext CreateDbContext(string[] args) => new(PostgresDatabase.Options(PlaceholderConnection));
}
