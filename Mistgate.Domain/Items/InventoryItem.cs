namespace Mistgate.Domain.Items;

/// <summary>
/// An item instance owned by a character (_character_inven_item). ItemIndex refers to the ITEM table.
/// </summary>
public sealed class InventoryItem
{
    /// <summary>item_uid sent to the client.</summary>
    public long Id { get; set; }

    public long CharacterId { get; set; }

    public int ItemIndex { get; set; }
    public int StackCount { get; set; } = 1;
    public int SmeltingLevel { get; set; }
    public int Durability { get; set; }
    public int TranceStep { get; set; }
    public int RefineStep { get; set; }
    public int Level { get; set; }
    public int Exp { get; set; }
    public int HoleCount { get; set; }

    public bool IsEquipped { get; set; }

    /// <summary>Equip slot when equipped (from the item's part type).</summary>
    public int? EquipSlot { get; set; }

    public bool IsLocked { get; set; }

    /// <summary>Unix seconds; 0 = permanent.</summary>
    public int PeriodEndTime { get; set; }

    public long LastUsedTime { get; set; }

    public int AcquisitionPath { get; set; }
    public int AcquisitionPathValue { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<ItemOption> RandomOptions { get; set; } = [];
}
