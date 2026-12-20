namespace Mistgate.Domain.Items;

/// <summary>
/// An item kept in a storage instead of the backpack. Mirrors the persistent fields of <see cref="InventoryItem"/>.
/// </summary>
public sealed class StorageItem
{
    public long Id { get; set; }
    public long CharacterId { get; set; }
    public StorageKind Kind { get; set; }

    public int ItemIndex { get; set; }
    public int StackCount { get; set; } = 1;
    public int SmeltingLevel { get; set; }
    public int Durability { get; set; }
    public int TranceStep { get; set; }
    public int RefineStep { get; set; }
    public int Level { get; set; }
    public int Exp { get; set; }
    public int HoleCount { get; set; }
    public int PeriodEndTime { get; set; }
    public int AcquisitionPath { get; set; }
    public int AcquisitionPathValue { get; set; }

    /// <summary>Random options as "type:value;type:value".</summary>
    public string Options { get; set; } = "";

    public DateTime StoredAt { get; set; } = DateTime.UtcNow;
}
