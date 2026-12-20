using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Costs;

/// <summary>
/// Pays table-defined costs: currencies (cost type = CostSubType) and materials (ITEM.UseId + count). Everything is
/// checked before anything is taken, so a failed payment changes nothing. Changes are tracked; caller saves.
/// </summary>
public sealed class CharacterCostService(GameDbContext db, InventoryService inventory, ItemUseRegistry uses)
{
    /// <summary>Total stack count the character holds (unequipped) for a material use id.</summary>
    public async Task<int> CountAsync(long characterId, int useId)
    {
        var itemIds = uses.ItemsFor(useId);

        var total = await db.Items
            .Where(item => item.CharacterId == characterId && !item.IsEquipped && itemIds.Contains(item.ItemIndex))
            .SumAsync(item => (int?)item.StackCount);

        return total ?? 0;
    }

    public async Task<long> BalanceAsync(long characterId, int costType)
    {
        var balance = await inventory.CurrencyAsync(characterId, costType);

        return balance.Amount;
    }

    /// <summary>
    /// Take all <paramref name="materials"/> (use id, count) and <paramref name="money"/> (cost type, amount) or nothing.
    /// Deleted/changed stacks go to <paramref name="deleted"/>, new balances to <paramref name="costs"/>.
    /// </summary>
    public async Task<bool> TryPayAsync(
        long characterId,
        IEnumerable<(int UseId, int Count)> materials,
        IEnumerable<(int CostType, long Amount)> money,
        List<_stack_item_info>? deleted = null,
        List<_cost_info>? costs = null)
    {
        var neededMaterials = materials
            .Where(material => material.UseId > 0 && material.Count > 0)
            .GroupBy(material => material.UseId)
            .Select(group => (UseId: group.Key, Count: group.Sum(material => material.Count)))
            .ToList();

        var neededMoney = money
            .Where(cost => cost.CostType > 0 && cost.Amount > 0)
            .GroupBy(cost => cost.CostType)
            .Select(group => (CostType: group.Key, Amount: group.Sum(cost => cost.Amount)))
            .ToList();

        var stacks = new List<(int Needed, List<InventoryItem> Items)>();

        foreach (var (useId, count) in neededMaterials)
        {
            var items = await SpendableItemsAsync(characterId, useId);
            if (items.Sum(item => item.StackCount) < count)
            {
                return false;
            }

            stacks.Add((count, items));
        }

        foreach (var (costType, amount) in neededMoney)
        {
            if (await BalanceAsync(characterId, costType) < amount)
            {
                return false;
            }
        }

        foreach (var (needed, items) in stacks)
        {
            ConsumeOldestFirst(items, needed, deleted);
        }

        foreach (var (costType, amount) in neededMoney)
        {
            var balance = await inventory.AddCurrencyAsync(characterId, costType, -amount);
            if (balance is not null)
            {
                costs?.Add(balance);
            }
        }

        return true;
    }

    public Task<bool> TryPayAsync(
        long characterId,
        IEnumerable<(int UseId, int Count)> materials,
        List<_stack_item_info>? deleted = null)
    {
        return TryPayAsync(characterId, materials, [], deleted, null);
    }

    /// <summary>Spend one currency. Returns the new balance, or null when it is insufficient.</summary>
    public Task<_cost_info?> SpendAsync(long characterId, int costType, long amount)
    {
        if (amount <= 0)
        {
            return CurrentAsync(characterId, costType);
        }

        return inventory.AddCurrencyAsync(characterId, costType, -amount);
    }

    public async Task<_cost_info?> CurrentAsync(long characterId, int costType)
    {
        return new _cost_info { CostSubType = costType, CurrentValue = await BalanceAsync(characterId, costType) };
    }

    private Task<List<InventoryItem>> SpendableItemsAsync(long characterId, int useId)
    {
        var itemIds = uses.ItemsFor(useId);

        return db.Items
            .Where(item => item.CharacterId == characterId
                && !item.IsEquipped
                && !item.IsLocked
                && itemIds.Contains(item.ItemIndex))
            .OrderBy(item => item.Id)
            .ToListAsync();
    }

    private void ConsumeOldestFirst(List<InventoryItem> items, int needed, List<_stack_item_info>? deleted)
    {
        var remaining = needed;

        foreach (var item in items)
        {
            if (remaining <= 0)
            {
                break;
            }

            var take = Math.Min(remaining, item.StackCount);
            inventory.Consume(item, take);
            remaining -= take;

            deleted?.Add(InventoryService.Stack(item));
        }
    }
}
