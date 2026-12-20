namespace Mistgate.Domain.Items;

/// <summary>Random passive or hole option rolled on an inventory item (one row per item, kind and slot).</summary>
public sealed class ItemExtraOption
{
    public long ItemUid { get; set; }
    public ItemExtraKind Kind { get; set; }
    public int Slot { get; set; }
    public int Value1 { get; set; }
    public int Value2 { get; set; }

    /// <summary>Comma separated extra values (hole sub options).</summary>
    public string SubValues { get; set; } = "";
}
