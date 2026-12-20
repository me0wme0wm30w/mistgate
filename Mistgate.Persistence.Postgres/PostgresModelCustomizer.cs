using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Mistgate.Persistence.Postgres;

/// <summary>
/// PostgreSQL additions to the shared GameDbContext model. Character names use the collation "NOCASE" (built into SQLite);
/// here it is declared as a nondeterministic ICU collation (case-insensitive, accent-sensitive), so name uniqueness and
/// equality stay case-insensitive like on SQLite. The migrations create it before the tables.
/// </summary>
public sealed class PostgresModelCustomizer(ModelCustomizerDependencies dependencies) : ModelCustomizer(dependencies)
{
    public const string NoCase = "NOCASE";

    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        modelBuilder.HasCollation(NoCase, locale: "und-u-ks-level2", provider: "icu", deterministic: false);
    }
}
