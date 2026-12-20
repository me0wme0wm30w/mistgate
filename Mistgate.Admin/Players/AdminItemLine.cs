namespace Mistgate.Admin.Players;

/// <summary>One inventory entry: item id (ITEM table), stack, equipped slot, enhancement.</summary>
public sealed record AdminItemLine(long ItemUid, int ItemId, int Count, bool Equipped, int? EquipSlot, int Enhancement);
