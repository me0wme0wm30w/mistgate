using Mistgate.GameData;

namespace Mistgate.Game.Items;

/// <summary>
/// Character equipment slots (ITEM_SLOT_INFO: SlotType 1 gear, 2/3 dragon gear, 4 succession, 5 magic stone, 6 mystical
/// piece, 7 magic orb, 8 ancient treasure, ...). Equipped items carry <see cref="InventoryItem.EquipSlot"/>: the slot number
/// for SlotType 0/1, otherwise SlotType * 100 + slot number.
/// </summary>
public sealed class EquipService(ItemOpsService itemOps)
{
    private const int SlotTypeFactor = 100;

    public static int Encode(int slotType, int position) => slotType <= 1 ? position : slotType * SlotTypeFactor + position;

    public CsvRow? SlotRow(int slotType, int position)
    {
        return itemOps.Table("ITEM_SLOT_INFO").Rows.FirstOrDefault(row =>
            row.Int("SlotType") == Math.Max(1, slotType) && row.Int("SlotNumber") == position);
    }

    /// <summary>True when the item definition fits the slot (main type + sub type list); unknown slots accept anything.</summary>
    public bool Fits(CsvRow definition, CsvRow? slot) => FitsSlot(definition, slot);

    /// <summary>First free-or-not ITEM_SLOT_INFO slot number of <paramref name="slotType"/> the item fits (0 = none). Used for
    /// starting gear and for EQUIP_ITEM without a position.</summary>
    public static int SlotFor(GameTables data, CsvRow definition, int slotType = 1)
    {
        return data.Table("ITEM_SLOT_INFO").Rows
            .Where(row => row.Int("SlotType") == Math.Max(1, slotType))
            .Where(row => row.Int("EquipMainType") > 0 && FitsSlot(definition, row))
            .Select(row => row.Int("SlotNumber"))
            .FirstOrDefault();
    }

    /// <summary>Equip an item into a slot; returns (error, unequipped item uid).</summary>
    public async Task<(int Result, long Unequipped)> EquipAsync(
        long characterId,
        long itemUid,
        int slotType,
        int position)
    {
        var item = await itemOps.Inv.FindAsync(characterId, itemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        if (item is null || definition is null)
        {
            return (ItemOpsService.ErrNotFound, 0);
        }

        var character = await itemOps.CharacterAsync(characterId);
        if (character is not null && !CanWear(definition, character.Level, character.ClassId))
        {
            return (ItemOpsService.ErrState, 0);
        }

        if (position <= 0)
        {
            position = SlotFor(itemOps.Data, definition, slotType);
        }

        if (position <= 0 || !Fits(definition, SlotRow(slotType, position)))
        {
            return (ItemOpsService.ErrState, 0);
        }

        var slotCode = Encode(slotType, position);
        var occupants = (await itemOps.Inv.ListAsync(characterId))
            .Where(other => other.IsEquipped && other.EquipSlot == slotCode && other.Id != item.Id);

        long unequippedId = 0;
        foreach (var occupant in occupants)
        {
            occupant.IsEquipped = false;
            occupant.EquipSlot = null;
            unequippedId = occupant.Id;
        }

        item.IsEquipped = true;
        item.EquipSlot = slotCode;

        return (ItemOpsService.Ok, unequippedId);
    }

    /// <summary>Take off whatever is in a slot; returns (error, unequipped uid).</summary>
    public async Task<(int Result, long Unequipped)> UnequipAsync(long characterId, int slotType, int position)
    {
        var slotCode = Encode(slotType, position);
        var items = await itemOps.Inv.ListAsync(characterId);

        // Gear equipped before slots were recorded has no EquipSlot: match it by the slot it fits.
        var item = items.FirstOrDefault(candidate => candidate.IsEquipped && candidate.EquipSlot == slotCode)
            ?? items.FirstOrDefault(candidate =>
                candidate.IsEquipped
                && candidate.EquipSlot is null
                && itemOps.Def(candidate.ItemIndex) is { } definition
                && SlotFor(itemOps.Data, definition, slotType) == position);
        if (item is null)
        {
            return (ItemOpsService.ErrNotFound, 0);
        }

        item.IsEquipped = false;
        item.EquipSlot = null;

        return (ItemOpsService.Ok, item.Id);
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    private static bool CanWear(CsvRow definition, int level, int classId)
    {
        if (definition.Int("ReqClassLevel") > level)
        {
            return false;
        }

        var requiredClass = definition.Int("ClassId");

        return requiredClass <= 0 || requiredClass == classId;
    }

    private static bool FitsSlot(CsvRow definition, CsvRow? slot)
    {
        if (slot is null)
        {
            return true;
        }

        if (slot.Int("EquipMainType") > 0 && slot.Int("EquipMainType") != definition.Int("MainType"))
        {
            return false;
        }

        var subTypes = slot["EquipSubType"]
            .Trim('(', ')')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return subTypes.Length == 0 || subTypes.Contains("0") || subTypes.Contains(definition["SubType"]);
    }
}
