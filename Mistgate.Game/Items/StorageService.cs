using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Game.Growth;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>
/// Warehouse and XDRACO storage: items move between <see cref="InventoryItem"/> (backpack) and <see cref="StorageItem"/> rows.
/// Storage uids are sent to the client offset by <see cref="UidOffset"/> so they never collide with backpack uids.
/// Size = INVENTORY_EXTEND.InventoryOpenCount (InventoryType 2 warehouse / 3 xdraco) + bought extensions.
/// </summary>
public sealed class StorageService(GameDbContext db, ItemOpsService itemOps, GrowthService growth)
{
    public const long UidOffset = 1L << 40;

    private const int WarehouseInventoryType = 2;
    private const int XdracoInventoryType = 3;
    private const int DefaultOpenSlots = 50;
    private const int DefaultMaxSlots = 999;

    private DbSet<StorageItem> Set => db.Set<StorageItem>();

    public static int InventoryType(StorageKind kind)
    {
        return kind == StorageKind.Xdraco ? XdracoInventoryType : WarehouseInventoryType;
    }

    public async Task<int> SizeAsync(long characterId, StorageKind kind)
    {
        var extend = ExtendRow(kind);
        var openSlots = PositiveOr(extend?.Int("InventoryOpenCount"), DefaultOpenSlots);
        var maxSlots = PositiveOr(extend?.Int("InventoryMaxCount"), DefaultMaxSlots);

        var extension = await growth.FindAsync(characterId, GrowthKind.InvenExtend, InventoryType(kind));
        var boughtSlots = extension?.Level ?? 0;

        return Math.Min(maxSlots, openSlots + boughtSlots);
    }

    public Task<List<StorageItem>> ListAsync(long characterId, StorageKind kind)
    {
        return Set
            .Where(i => i.CharacterId == characterId && i.Kind == kind)
            .OrderBy(i => i.Id)
            .ToListAsync();
    }

    public static _character_inven_item View(StorageItem item)
    {
        var view = new _character_inven_item
        {
            ItemUid = StorageUid(item),
            ItemIndex = (uint)item.ItemIndex,
            SmeltingLevel = (uint)item.SmeltingLevel,
            StackCount = item.StackCount,
            Durability = item.Durability,
            PeriodEndTime = item.PeriodEndTime,
            TranceStep = item.TranceStep,
            RefineStep = (uint)item.RefineStep,
            Level = item.Level,
            Exp = item.Exp,
            HoleCount = item.HoleCount,
            AcquisitionPath = item.AcquisitionPath,
            AcquisitionPathValue = item.AcquisitionPathValue,
        };

        var options = ItemOpsService.DecodeOptions(item.Options);
        view.RandomOptionList.AddRange(ItemOpsService.OptionInfos(options));

        return view;
    }

    /// <summary>Backpack -> storage. Returns (error, storage row, remaining backpack item or null when fully moved).</summary>
    public async Task<(int Result, StorageItem? Stored, InventoryItem? Left)> SaveAsync(
        long characterId,
        StorageKind kind,
        ulong itemUid,
        int count)
    {
        var item = await itemOps.FindAsync(characterId, itemUid);
        if (item is null)
        {
            return (ItemOpsService.ErrNotFound, null, null);
        }

        if (item.IsEquipped || item.IsLocked)
        {
            return (ItemOpsService.ErrLocked, null, null);
        }

        count = count <= 0 ? item.StackCount : Math.Min(count, item.StackCount);

        var stored = await ListAsync(characterId, kind);
        var target = itemOps.Inv.IsStackable(item.ItemIndex)
            ? stored.FirstOrDefault(s => s.ItemIndex == item.ItemIndex)
            : null;

        if (target is null)
        {
            if (stored.Count >= await SizeAsync(characterId, kind))
            {
                return (ItemOpsService.ErrMax, null, null);
            }

            target = NewStorageItem(characterId, kind, item);
            Set.Add(target);
        }

        target.StackCount += count;
        item.StackCount -= count;

        if (item.StackCount <= 0)
        {
            itemOps.Inv.Delete(item);
            return (ItemOpsService.Ok, target, null);
        }

        return (ItemOpsService.Ok, target, item);
    }

    /// <summary>Storage -> backpack. Returns (error, remaining storage row or null, backpack item).</summary>
    public async Task<(int Result, StorageItem? Left, InventoryItem? Taken)> TakeOutAsync(
        long characterId,
        StorageKind kind,
        ulong itemUid,
        int count)
    {
        var storageId = (long)itemUid >= UidOffset ? (long)itemUid - UidOffset : (long)itemUid;

        var stored = await Set.FirstOrDefaultAsync(item =>
            item.CharacterId == characterId && item.Kind == kind && item.Id == storageId);
        if (stored is null)
        {
            return (ItemOpsService.ErrNotFound, null, null);
        }

        count = count <= 0 ? stored.StackCount : Math.Min(count, stored.StackCount);

        InventoryItem taken;
        if (itemOps.Inv.IsStackable(stored.ItemIndex))
        {
            taken = await itemOps.Inv.AddItemAsync(characterId, stored.ItemIndex, count, obtained: false);
        }
        else
        {
            taken = NewInventoryItem(characterId, stored, count);
            db.Items.Add(taken);
        }

        stored.StackCount -= count;

        if (stored.StackCount <= 0)
        {
            Set.Remove(stored);
            return (ItemOpsService.Ok, null, taken);
        }

        return (ItemOpsService.Ok, stored, taken);
    }

    /// <summary>
    /// Buy storage slots: by extend item (INVENTORY_EXTEND_ITEM of this storage) or currency per slot
    /// (INVENTORY_EXTEND / _VALUE). The request is cut to the slots left before anything is charged.
    /// </summary>
    public async Task<(int Result, int Added)> ExtendAsync(
        long characterId,
        StorageKind kind,
        int count,
        ulong useItemUid,
        int useItemCount,
        ItemChanges changes)
    {
        var type = InventoryType(kind);
        var extend = ExtendRow(kind);
        var maxSlots = PositiveOr(extend?.Int("InventoryMaxCount"), DefaultMaxSlots);
        var size = await SizeAsync(characterId, kind);
        var room = Math.Max(0, maxSlots - size);
        if (room == 0)
        {
            return (ItemOpsService.ErrMax, 0);
        }

        var (result, added) = useItemUid != 0
            ? await ChargeWithItemAsync(characterId, type, useItemUid, useItemCount, room, changes)
            : await ChargeWithCurrencyAsync(characterId, type, extend, size, Math.Clamp(count, 1, room), changes);

        if (result != ItemOpsService.Ok)
        {
            return (result, 0);
        }

        var extension = await growth.GetAsync(characterId, GrowthKind.InvenExtend, type);
        extension.Level += added;

        return (ItemOpsService.Ok, added);
    }

    public static ulong StorageUid(StorageItem item) => (ulong)(item.Id + UidOffset);

    public Task SaveChangesAsync() => db.SaveChangesAsync();

    public static string Describe(StorageItem item) => item.ItemIndex.ToString(CultureInfo.InvariantCulture);

    private static int PositiveOr(int? value, int fallback) => value is > 0 ? value.Value : fallback;

    private CsvRow? ExtendRow(StorageKind kind)
    {
        return itemOps.Table("INVENTORY_EXTEND").Where("InventoryType", InventoryType(kind)).FirstOrDefault();
    }

    private async Task<(int Result, int Added)> ChargeWithItemAsync(
        long characterId,
        int type,
        ulong useItemUid,
        int useItemCount,
        int room,
        ItemChanges changes)
    {
        var item = await itemOps.FindAsync(characterId, useItemUid);
        if (item is null)
        {
            return (ItemOpsService.ErrNotFound, 0);
        }

        var ticket = itemOps.Table("INVENTORY_EXTEND_ITEM").Where("InventoryType", type)
            .FirstOrDefault(row => itemOps.Matches(item, row.Int("ExtendItemUseId")));
        if (ticket is null)
        {
            return (ItemOpsService.ErrState, 0);
        }

        var slotsPerItem = Math.Max(1, ticket.Int("ExtendValue"));
        var itemCount = Math.Clamp(useItemCount, 1, (room + slotsPerItem - 1) / slotsPerItem);
        var result = await itemOps.ChargeAsync(characterId, changes, uids: [(useItemUid, itemCount)]);

        return (result, Math.Min(room, slotsPerItem * itemCount));
    }

    /// <summary>Each new slot costs the price of the INVENTORY_EXTEND_VALUE section it falls in.</summary>
    private async Task<(int Result, int Added)> ChargeWithCurrencyAsync(
        long characterId,
        int type,
        CsvRow? extend,
        int size,
        int count,
        ItemChanges changes)
    {
        var added = count;

        var sections = itemOps.Table("INVENTORY_EXTEND_VALUE")
            .Where("InventoryType", type)
            .OrderBy(row => row.Int("SectionCountMax"))
            .ToList();

        var costs = new List<(int, long)>();
        for (var slot = 1; slot <= added; slot++)
        {
            var section = sections.FirstOrDefault(row => size + slot <= row.Int("SectionCountMax"))
                ?? sections.LastOrDefault();

            if (section is not null)
            {
                costs.Add((section.Int("ExtendValueType"), section.Long("ExtendValue")));
            }
            else if (extend is not null)
            {
                costs.Add((extend.Int("ExtendValueType"), extend.Long("ExtendValue")));
            }
        }

        var result = await itemOps.ChargeAsync(characterId, changes, costs: costs);

        return (result, added);
    }

    private static StorageItem NewStorageItem(long characterId, StorageKind kind, InventoryItem item)
    {
        return new StorageItem
        {
            CharacterId = characterId,
            Kind = kind,
            ItemIndex = item.ItemIndex,
            StackCount = 0,
            SmeltingLevel = item.SmeltingLevel,
            Durability = item.Durability,
            TranceStep = item.TranceStep,
            RefineStep = item.RefineStep,
            Level = item.Level,
            Exp = item.Exp,
            HoleCount = item.HoleCount,
            PeriodEndTime = item.PeriodEndTime,
            AcquisitionPath = item.AcquisitionPath,
            AcquisitionPathValue = item.AcquisitionPathValue,
            Options = ItemOpsService.EncodeOptions(item.RandomOptions),
        };
    }

    private static InventoryItem NewInventoryItem(long characterId, StorageItem stored, int count)
    {
        return new InventoryItem
        {
            CharacterId = characterId,
            ItemIndex = stored.ItemIndex,
            StackCount = count,
            SmeltingLevel = stored.SmeltingLevel,
            Durability = stored.Durability,
            TranceStep = stored.TranceStep,
            RefineStep = stored.RefineStep,
            Level = stored.Level,
            Exp = stored.Exp,
            HoleCount = stored.HoleCount,
            PeriodEndTime = stored.PeriodEndTime,
            AcquisitionPath = stored.AcquisitionPath,
            AcquisitionPathValue = stored.AcquisitionPathValue,
            RandomOptions = ItemOpsService.DecodeOptions(stored.Options),
        };
    }
}
