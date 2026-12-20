using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Growth;
using Mistgate.Persistence;

namespace Mistgate.Game.Growth;

/// <summary>
/// Read/write <see cref="CharacterGrowth"/> counters and <see cref="CharacterSlotBinding"/> slots (tracked; save via
/// the DbContext).
/// </summary>
public sealed class GrowthService(GameDbContext db)
{
    private DbSet<CharacterGrowth> Growth => db.Set<CharacterGrowth>();

    private DbSet<CharacterSlotBinding> Bindings => db.Set<CharacterSlotBinding>();

    public async Task<CharacterGrowth?> FindAsync(long characterId, GrowthKind kind, long key)
    {
        // Rows added earlier in this request are not in the database yet.
        var tracked = Growth.Local.FirstOrDefault(row =>
            row.CharacterId == characterId && row.Kind == kind && row.Key == key);
        if (tracked is not null)
        {
            return tracked;
        }

        return await Growth.FirstOrDefaultAsync(row =>
            row.CharacterId == characterId && row.Kind == kind && row.Key == key);
    }

    /// <summary>Existing row or a new tracked one (all zero).</summary>
    public async Task<CharacterGrowth> GetAsync(long characterId, GrowthKind kind, long key)
    {
        var row = await FindAsync(characterId, kind, key);
        if (row is null)
        {
            row = new CharacterGrowth { CharacterId = characterId, Kind = kind, Key = key };
            Growth.Add(row);
        }

        row.UpdatedAt = DateTime.UtcNow;

        return row;
    }

    public async Task<List<CharacterGrowth>> ListAsync(long characterId, GrowthKind kind)
    {
        var rows = await Growth.Where(row => row.CharacterId == characterId && row.Kind == kind).ToListAsync();

        var trackedOnly = Growth.Local
            .Where(row => row.CharacterId == characterId && row.Kind == kind)
            .ToList()
            .Where(row => !rows.Contains(row))
            .ToList();

        rows.AddRange(trackedOnly);

        return rows;
    }

    public async Task<CharacterSlotBinding?> BindingAsync(long characterId, BindingKind kind, long owner, int slot)
    {
        var tracked = Bindings.Local.FirstOrDefault(binding =>
            binding.CharacterId == characterId
            && binding.Kind == kind
            && binding.Owner == owner
            && binding.Slot == slot
            && db.Entry(binding).State != EntityState.Deleted);

        if (tracked is not null)
        {
            return tracked;
        }

        return await Bindings.FirstOrDefaultAsync(binding =>
            binding.CharacterId == characterId
            && binding.Kind == kind
            && binding.Owner == owner
            && binding.Slot == slot);
    }

    /// <summary>All bindings of a kind (optionally for one owner).</summary>
    public async Task<List<CharacterSlotBinding>> BindingsAsync(long characterId, BindingKind kind, long? owner = null)
    {
        var query = Bindings.Where(binding => binding.CharacterId == characterId && binding.Kind == kind);

        if (owner is { } ownerId)
        {
            query = query.Where(binding => binding.Owner == ownerId);
        }

        var bindings = await query.ToListAsync();

        return bindings.Where(binding => db.Entry(binding).State != EntityState.Deleted).ToList();
    }

    /// <summary>Set a slot; returns the previous value (0 = was empty). A value of 0 clears the slot.</summary>
    public async Task<long> BindAsync(long characterId, BindingKind kind, long owner, int slot, long value)
    {
        var binding = await BindingAsync(characterId, kind, owner, slot);
        var previous = binding?.Value ?? 0;

        if (value == 0)
        {
            if (binding is not null)
            {
                Bindings.Remove(binding);
            }
        }
        else if (binding is null)
        {
            Bindings.Add(new CharacterSlotBinding
            {
                CharacterId = characterId,
                Kind = kind,
                Owner = owner,
                Slot = slot,
                Value = value,
            });
        }
        else
        {
            binding.Value = value;
        }

        return previous;
    }

    /// <summary>
    /// Remove every binding of a kind whose value is <paramref name="value"/> (e.g. an item leaving all decks). Returns
    /// the removed rows.
    /// </summary>
    public async Task<List<CharacterSlotBinding>> UnbindValueAsync(long characterId, BindingKind kind, long value)
    {
        var bindings = await BindingsAsync(characterId, kind);
        var removed = bindings.Where(binding => binding.Value == value).ToList();

        Bindings.RemoveRange(removed);

        return removed;
    }

    public Task SaveAsync() => db.SaveChangesAsync();
}
