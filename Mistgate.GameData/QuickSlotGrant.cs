namespace Mistgate.GameData;

/// <summary>
/// Starting consumable from CLASS_CREATE (QuickSlotN_Item / _ItemCount) bound to quick slot QuickSlotAutoN (the
/// auto-use potion slots).
/// </summary>
public sealed record QuickSlotGrant(int SlotIndex, int ItemId, int Count);
