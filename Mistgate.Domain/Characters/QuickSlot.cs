namespace Mistgate.Domain.Characters;

/// <summary>Quick slot binding (_quick_slot {slot_index, item_index}).</summary>
public sealed class QuickSlot
{
    public long CharacterId { get; set; }
    public int SlotIndex { get; set; }
    public int ItemIndex { get; set; }
}
