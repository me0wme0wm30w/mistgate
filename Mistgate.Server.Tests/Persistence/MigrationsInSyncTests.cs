using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Mistgate.Persistence;
using Mistgate.Persistence.Postgres;
using Xunit;

namespace Mistgate.Server.Tests.Persistence;

/// <summary>
/// Both migration sets (SQLite: Mistgate.Persistence, PostgreSQL: Mistgate.Persistence.Postgres) must describe the current
/// model,
/// i.e. "dotnet ef migrations has-pending-model-changes" is clean for each: a model change needs a migration in both
/// (tools/deploy.sh adds them). Needs no database: the snapshots are compared with the model in memory.
/// </summary>
public sealed class MigrationsInSyncTests
{
    [Fact]
    public void SqliteMigrationsMatchModel()
    {
        var options = new DbContextOptionsBuilder<GameDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        AssertNoPendingModelChanges(options);
    }

    [Fact]
    public void PostgresMigrationsMatchModel()
    {
        var options = PostgresDatabase.Options("Host=localhost;Database=mistgate;Username=mistgate");

        AssertNoPendingModelChanges(options);
    }

    private static void AssertNoPendingModelChanges(DbContextOptions<GameDbContext> options)
    {
        using var db = new GameDbContext(options);
        var snapshot = db.GetService<IMigrationsAssembly>().ModelSnapshot?.Model;
        Assert.NotNull(snapshot);

        if (snapshot is IMutableModel mutable)
        {
            snapshot = mutable.FinalizeModel();
        }

        var snapshotModel = db.GetService<IModelRuntimeInitializer>().Initialize(snapshot);
        var model = db.GetService<IDesignTimeModel>().Model;
        var differ = db.GetService<IMigrationsModelDiffer>();

        var hasDifferences = differ.HasDifferences(snapshotModel.GetRelationalModel(), model.GetRelationalModel());

        Assert.False(hasDifferences, $"{db.Database.ProviderName}: the model has changes without a migration");
    }
}
