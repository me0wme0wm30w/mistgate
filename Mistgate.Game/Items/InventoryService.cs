using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Game.Achievements;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>
/// Shared item + currency operations for every handler. Changes are tracked on the scoped DbContext;
/// call <see cref="SaveAsync"/> once at the end of the handler. Items obtained and currency gained or spent count on the
/// play-data counters in the same unit of work.
/// </summary>
public sealed class InventoryService(GameDbContext db, GameTables data, PlayDataService playData)
{
    public Task<InventoryItem?> FindAsync(long characterId, long itemUid)
    {
        return db.Items
            .Include(item => item.RandomOptions)
            .FirstOrDefaultAsync(item => item.CharacterId == characterId && item.Id == itemUid);
    }

    public Task<List<InventoryItem>> ListAsync(long characterId)
    {
        return db.Items
            .Include(item => item.RandomOptions)
            .Where(item => item.CharacterId == characterId)
            .ToListAsync();
    }

    public Task<List<InventoryItem>> FindManyAsync(long characterId, IEnumerable<long> uids)
    {
        var wanted = uids.ToList();

        return db.Items
            .Include(item => item.RandomOptions)
            .Where(item => item.CharacterId == characterId && wanted.Contains(item.Id))
            .ToListAsync();
    }

    /// <summary>ITEM table row for an item index, or null.</summary>
    public CsvRow? Def(int itemIndex) => data.Table("ITEM").Find("ItemId", itemIndex);

    public bool IsStackable(int itemIndex) => Def(itemIndex)?.Int("Stackable") > 0;

    /// <summary>
    /// Add items; stackable items merge into an existing stack. Returns the created/updated rows (save first to get uids).
    /// <paramref name="obtained"/> false: the items only come back (out of storage), they do not count as obtained.
    /// </summary>
    public async Task<InventoryItem> AddItemAsync(
        long characterId,
        int itemIndex,
        int count = 1,
        int acquisitionPath = 0,
        bool obtained = true)
    {
        count = Math.Max(1, count);

        if (obtained)
        {
            await CountObtainedAsync(characterId, itemIndex, count);
        }

        if (IsStackable(itemIndex))
        {
            var stack = await db.Items.FirstOrDefaultAsync(item =>
                item.CharacterId == characterId && item.ItemIndex == itemIndex && !item.IsEquipped);
            if (stack is not null)
            {
                stack.StackCount += count;
                return stack;
            }
        }

        var newItem = new InventoryItem
        {
            CharacterId = characterId,
            ItemIndex = itemIndex,
            StackCount = count,
            Durability = Def(itemIndex)?.Int("Durability") ?? 0,
            AcquisitionPath = acquisitionPath,
        };
        db.Items.Add(newItem);

        return newItem;
    }

    /// <summary>
    /// Items obtained on the play-data counters, for grants that add to a stack of this unit of work themselves
    /// (<see cref="AddItemAsync"/> counts its own additions).
    /// </summary>
    public Task CountObtainedAsync(long characterId, int itemIndex, int count)
    {
        return playData.ItemObtainedAsync(null, characterId, itemIndex, count);
    }

    /// <summary>
    /// Remove <paramref name="count"/> from a stack (deletes at 0). Returns false, changing nothing, when the count is not
    /// positive, the stack is short or the item is locked.
    /// </summary>
    public bool Consume(InventoryItem item, int count = 1)
    {
        if (count <= 0 || item.StackCount < count || item.IsLocked)
        {
            return false;
        }

        item.StackCount -= count;
        if (item.StackCount <= 0)
        {
            db.Items.Remove(item);
        }

        return true;
    }

    public void Delete(InventoryItem item) => db.Items.Remove(item);

    public async Task<CharacterCurrency> CurrencyAsync(long characterId, int costSubType)
    {
        // A row added earlier in this unit of work (not saved yet) is only in Local: reuse it instead of adding a duplicate key.
        var currency = db.Currencies.Local.FirstOrDefault(row => row.CharacterId == characterId && row.CostSubType == costSubType)
            ?? await db.Currencies.FirstOrDefaultAsync(row => row.CharacterId == characterId && row.CostSubType == costSubType);

        if (currency is null)
        {
            currency = new CharacterCurrency { CharacterId = characterId, CostSubType = costSubType };
            db.Currencies.Add(currency);
        }

        return currency;
    }

    /// <summary>Add (or with a negative amount, spend) currency. Returns null when the balance would go negative.</summary>
    public async Task<_cost_info?> AddCurrencyAsync(long characterId, int costSubType, long amount)
    {
        var currency = await CurrencyAsync(characterId, costSubType);
        if (currency.Amount + amount < 0)
        {
            return null;
        }

        currency.Amount += amount;
        await playData.MoneyChangedAsync(null, characterId, costSubType, amount);

        return new _cost_info { CostSubType = costSubType, CurrentValue = currency.Amount };
    }

    public Task SaveAsync() => db.SaveChangesAsync();

    public static _character_inven_item View(InventoryItem item) => ItemViews.Item(item);

    public static _stack_item_info Stack(InventoryItem item)
    {
        return new _stack_item_info
        {
            Itemuid = (ulong)item.Id,
            Itemcount = Math.Max(0, item.StackCount),
            ItemLastusedtime = item.LastUsedTime,
        };
    }
}
