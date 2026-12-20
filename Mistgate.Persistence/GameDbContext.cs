using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Accounts;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Domain.Quests;
using Mistgate.Domain.Skills;

namespace Mistgate.Persistence;

/// <summary>
/// Game database. SQLite by default (single file, zero setup for localhost / small VPS) or PostgreSQL
/// (Mistgate:DatabaseProvider; options in Mistgate.Persistence.Postgres). The model is shared; schema changes go through EF Core
/// migrations, one set per provider: Persistence/Migrations (SQLite) and Persistence.Postgres/Migrations.
/// </summary>
public sealed class GameDbContext(DbContextOptions<GameDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Character> Characters => Set<Character>();

    public DbSet<InventoryItem> Items => Set<InventoryItem>();

    public DbSet<CharacterSkill> Skills => Set<CharacterSkill>();

    public DbSet<CharacterQuest> Quests => Set<CharacterQuest>();

    public DbSet<CharacterCurrency> Currencies => Set<CharacterCurrency>();

    public DbSet<QuickSlot> QuickSlots => Set<QuickSlot>();

    public DbSet<GameOption> Options => Set<GameOption>();

    private readonly List<Func<Task>> _afterSave = [];

    /// <summary>
    /// Work to run once after the next successful save of this context (what only counts once it is saved, such as
    /// play statistics). The work runs outside this context's changes and must not throw.
    /// </summary>
    public void AfterNextSave(Func<Task> work) => _afterSave.Add(work);

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        var work = _afterSave.ToList();
        _afterSave.Clear();
        foreach (var afterSave in work)
        {
            await afterSave();
        }

        return saved;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GameDbContext).Assembly);
    }
}
