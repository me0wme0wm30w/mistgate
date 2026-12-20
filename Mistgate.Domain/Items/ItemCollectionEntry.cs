namespace Mistgate.Domain.Items;

/// <summary>An item registered into an item collection slot (ITEM_COLLECTION).</summary>
public sealed class ItemCollectionEntry
{
    public long CharacterId { get; set; }
    public int CollectionId { get; set; }
    public int Slot { get; set; }
    public int ItemIndex { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
}
