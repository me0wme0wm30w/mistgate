using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Domain.Runtime;
using Mistgate.Persistence;

namespace Mistgate.Game.Runtime;

/// <summary>
/// Runtime state snapshots in the game database (table runtime_state: key, layout version, JSON, saved-at), so they
/// follow the database to a new machine and are shared by every node of a cluster.
/// </summary>
public sealed class DatabaseRuntimeStateStore(IServiceScopeFactory scopes) : IRuntimeStateStore
{
    public async Task SaveAsync(IReadOnlyCollection<RuntimeStateRecord> records)
    {
        if (records.Count == 0)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
        var keys = records.Select(record => record.Key).ToList();

        var saved = await db.Set<RuntimeStateRecord>()
            .Where(record => keys.Contains(record.Key))
            .ToDictionaryAsync(record => record.Key);

        foreach (var record in records)
        {
            if (saved.TryGetValue(record.Key, out var existing))
            {
                existing.Version = record.Version;
                existing.Payload = record.Payload;
                existing.SavedAt = record.SavedAt;
            }
            else
            {
                db.Add(record);
            }
        }

        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<RuntimeStateRecord>> LoadAsync(string keyPrefix)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();

        return await db.Set<RuntimeStateRecord>()
            .AsNoTracking()
            .Where(record => record.Key.StartsWith(keyPrefix))
            .ToListAsync();
    }
}
