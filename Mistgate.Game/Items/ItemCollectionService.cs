using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Items;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>Item collections (ITEM_COLLECTION ItemUseId01..08 / Smelting01..08): registering consumes the item into the slot.</summary>
public sealed class ItemCollectionService(GameDbContext db, ItemOpsService itemOps)
{
    public const int Slots = 8;

    private DbSet<ItemCollectionEntry> Set => db.Set<ItemCollectionEntry>();

    public CsvRow? Def(int collectionId) => itemOps.Table("ITEM_COLLECTION").Find("CollectionId", collectionId);

    public Task<List<ItemCollectionEntry>> EntriesAsync(long characterId, int collectionId) =>
        Set.Where(entry => entry.CharacterId == characterId && entry.CollectionId == collectionId).ToListAsync();

    public async Task<int> RegisterAsync(
        long characterId,
        int collectionId,
        int slot,
        long itemUid,
        ItemChanges changes)
    {
        var collection = Def(collectionId);
        if (collection is null || slot < 1 || slot > Slots)
        {
            return ItemOpsService.ErrNotFound;
        }

        var requiredItem = collection.Int($"ItemUseId{slot:00}");
        if (requiredItem == 0)
        {
            return ItemOpsService.ErrFailed;
        }

        var slotTaken = await Set.AnyAsync(entry =>
            entry.CharacterId == characterId && entry.CollectionId == collectionId && entry.Slot == slot);
        if (slotTaken)
        {
            return ItemOpsService.ErrState;
        }

        var item = await itemOps.FindAsync(characterId, (ulong)itemUid);
        if (item is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var requiredSmelting = collection.Int($"Smelting{slot:00}");
        if (!itemOps.Matches(item, requiredItem) || item.SmeltingLevel < requiredSmelting || item.IsEquipped)
        {
            return ItemOpsService.ErrState;
        }

        var itemIndex = item.ItemIndex;
        var chargeResult = await itemOps.ChargeAsync(characterId, changes, uids: [((ulong)itemUid, 1)]);
        if (chargeResult != ItemOpsService.Ok)
        {
            return chargeResult;
        }

        Set.Add(new ItemCollectionEntry
        {
            CharacterId = characterId,
            CollectionId = collectionId,
            Slot = slot,
            ItemIndex = itemIndex,
        });

        return ItemOpsService.Ok;
    }

    public async Task<(_item_collection_info Info, bool Complete)> InfoAsync(long characterId, int collectionId)
    {
        var collection = Def(collectionId);

        // Slots registered in this request are still only in the change tracker.
        var savedSlots = (await EntriesAsync(characterId, collectionId)).Select(entry => entry.Slot);
        var pendingSlots = Set.Local
            .Where(entry => entry.CharacterId == characterId && entry.CollectionId == collectionId)
            .Select(entry => entry.Slot);
        var filledSlots = savedSlots
            .Concat(pendingSlots)
            .Distinct()
            .OrderBy(slot => slot)
            .ToList();

        var info = new _item_collection_info
        {
            CollectionId = collectionId,
            PhaseGroupId = collection?.Int("PhaseGroupId") ?? 0,
        };
        info.CollectSlotList.AddRange(filledSlots);

        var complete = collection is not null
            && Enumerable.Range(1, Slots)
                .Where(slot => collection.Int($"ItemUseId{slot:00}") > 0)
                .All(filledSlots.Contains);

        return (info, complete);
    }

    public Task SaveAsync() => db.SaveChangesAsync();
}
