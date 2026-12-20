namespace Mistgate.Domain.Items;

/// <summary>Random option rolled on an item (ItemOptionInfo).</summary>
public sealed class ItemOption
{
    public int Type { get; set; }
    public int Value { get; set; }
}
