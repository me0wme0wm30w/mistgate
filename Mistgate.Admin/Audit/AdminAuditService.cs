using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Admin;
using Mistgate.Persistence;

namespace Mistgate.Admin.Audit;

/// <summary>The admin audit log: every operator action from the panel or its API, and the queries over it.</summary>
public sealed class AdminAuditService(GameDbContext db)
{
    public const int MaxPage = 500;

    private DbSet<AdminAuditEntry> Entries => db.Set<AdminAuditEntry>();

    /// <summary>Record an action (saved at once). Actor, action and target are cut to their column lengths.</summary>
    public async Task<AdminAuditEntry> WriteAsync(
        string actor,
        string action,
        string target,
        string? oldValue = null,
        string? newValue = null,
        string? details = null)
    {
        var entry = new AdminAuditEntry
        {
            Actor = Clip(actor, AdminAuditEntry.MaxActorLength),
            Action = Clip(action, AdminAuditEntry.MaxActionLength),
            Target = Clip(target, AdminAuditEntry.MaxTargetLength),
            OldValue = oldValue,
            NewValue = newValue,
            Details = details,
        };

        Entries.Add(entry);
        await db.SaveChangesAsync();

        return entry;
    }

    private static string Clip(string text, int maxLength) => text.Length <= maxLength ? text : text[..maxLength];

    /// <summary>Newest first, filtered by the query's fields (each optional).</summary>
    public Task<List<AdminAuditEntry>> ListAsync(AuditQuery query)
    {
        var entries = Entries.AsNoTracking();

        if (!string.IsNullOrEmpty(query.Action))
        {
            entries = entries.Where(entry => entry.Action.StartsWith(query.Action));
        }

        if (!string.IsNullOrEmpty(query.Target))
        {
            entries = entries.Where(entry => entry.Target == query.Target);
        }

        if (!string.IsNullOrEmpty(query.Actor))
        {
            entries = entries.Where(entry => entry.Actor == query.Actor);
        }

        if (query.BeforeId is { } beforeId)
        {
            entries = entries.Where(entry => entry.Id < beforeId);
        }

        return entries
            .OrderByDescending(entry => entry.Id)
            .Take(Math.Clamp(query.Limit, 1, MaxPage))
            .ToListAsync();
    }
}
