using Mistgate.Domain.Items;

namespace Mistgate.Game.Items;

/// <summary>
/// Works out which inventory stacks an all-or-nothing charge takes from, without changing anything. The plan maps each
/// item to the number of units to remove.
/// </summary>
internal sealed class ItemChargePlanner(ItemOpsService itemOps, long characterId)
{
    public Dictionary<InventoryItem, int> Plan { get; } = [];

    /// <summary>Reserves items requested by uid. Returns an <see cref="ItemOpsService"/> result code.</summary>
    public async Task<int> AddExplicitItemsAsync(IEnumerable<(ulong Uid, int Count)>? uids)
    {
        var requested = (uids ?? [])
            .Where(entry => entry.Uid != 0)
            .GroupBy(entry => entry.Uid)
            .Select(group => (Uid: group.Key, Count: Math.Max(1, group.Sum(entry => entry.Count))))
            .ToList();

        if (requested.Count == 0)
        {
            return ItemOpsService.Ok;
        }

        var found = await itemOps.Inv.FindManyAsync(characterId, requested.Select(entry => (long)entry.Uid));

        foreach (var (itemUid, count) in requested)
        {
            var item = found.FirstOrDefault(candidate => candidate.Id == (long)itemUid);

            if (item is null)
            {
                return ItemOpsService.ErrNotFound;
            }

            if (item.IsLocked)
            {
                return ItemOpsService.ErrLocked;
            }

            if (item.StackCount < count)
            {
                return ItemOpsService.ErrMaterial;
            }

            Plan[item] = count;
        }

        return ItemOpsService.Ok;
    }

    /// <summary>Reserves materials by item id or use id. Returns an <see cref="ItemOpsService"/> result code.</summary>
    public async Task<int> AddMaterialsAsync(IEnumerable<(int Id, long Count)>? materials, ICollection<long>? exclude)
    {
        var needed = (materials ?? [])
            .Where(material => material.Id > 0 && material.Count > 0)
            .GroupBy(material => material.Id)
            .Select(group => (Id: group.Key, Count: group.Sum(material => material.Count)))
            .ToList();

        if (needed.Count == 0)
        {
            return ItemOpsService.Ok;
        }

        var items = await itemOps.Inv.ListAsync(characterId);

        foreach (var (id, count) in needed)
        {
            var remaining = Reserve(items, id, count, exclude);
            if (remaining > 0)
            {
                return ItemOpsService.ErrMaterial;
            }
        }

        return ItemOpsService.Ok;
    }

    /// <summary>Reserves up to <paramref name="count"/> units and returns how many are still missing.</summary>
    private long Reserve(IEnumerable<InventoryItem> items, int id, long count, ICollection<long>? exclude)
    {
        // Exact item ids are used up before items that only share the use id.
        var candidates = items
            .Where(item => IsSpendable(item, exclude) && itemOps.Matches(item, id))
            .OrderBy(item => item.ItemIndex == id ? 0 : 1)
            .ThenBy(item => item.Id);

        var remaining = count;

        foreach (var item in candidates)
        {
            if (remaining <= 0)
            {
                break;
            }

            var alreadyPlanned = Plan.GetValueOrDefault(item);
            var take = (int)Math.Min(remaining, item.StackCount - alreadyPlanned);

            if (take <= 0)
            {
                continue;
            }

            Plan[item] = alreadyPlanned + take;
            remaining -= take;
        }

        return remaining;
    }

    private static bool IsSpendable(InventoryItem item, ICollection<long>? exclude)
    {
        return !item.IsEquipped && !item.IsLocked && (exclude is null || !exclude.Contains(item.Id));
    }
}
