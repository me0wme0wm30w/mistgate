using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Persistence;

namespace Mistgate.Game.Items;

/// <summary>Backpack slots of the characters touched by one request, counting that request's unsaved changes.</summary>
internal sealed class BackpackSpace(GameDbContext db)
{
    private readonly Dictionary<long, int> _capacity = [];

    public async Task<int> FreeSlotsAsync(long characterId)
    {
        var capacity = await CapacityAsync(characterId);
        var savedCount = await db.Items.CountAsync(item => item.CharacterId == characterId && !item.IsEquipped);

        var pendingEntries = db.ChangeTracker.Entries<InventoryItem>()
            .Where(entry => entry.Entity.CharacterId == characterId && !entry.Entity.IsEquipped)
            .ToList();
        var added = pendingEntries.Count(entry => entry.State == EntityState.Added);
        var deleted = pendingEntries.Count(entry => entry.State == EntityState.Deleted);

        return capacity - (savedCount + added - deleted);
    }

    /// <summary>True when the character already has an unequipped stack of the item (saved or pending).</summary>
    public async Task<bool> HasStackAsync(long characterId, int itemIndex)
    {
        var hasPending = db.Items.Local.Any(item => item.CharacterId == characterId
            && item.ItemIndex == itemIndex
            && !item.IsEquipped
            && db.Entry(item).State != EntityState.Deleted);

        if (hasPending)
        {
            return true;
        }

        return await db.Items.AnyAsync(item => item.CharacterId == characterId
            && item.ItemIndex == itemIndex
            && !item.IsEquipped);
    }

    private async Task<int> CapacityAsync(long characterId)
    {
        if (_capacity.TryGetValue(characterId, out var capacity))
        {
            return capacity;
        }

        var extension = await db.Set<CharacterGrowth>()
            .AsNoTracking()
            .FirstOrDefaultAsync(growth => growth.CharacterId == characterId
                && growth.Kind == GrowthKind.InvenExtend
                && growth.Key == 1);

        capacity = InventoryCapacity.BaseSlots + (extension?.Level ?? 0);
        _capacity[characterId] = capacity;

        return capacity;
    }
}
