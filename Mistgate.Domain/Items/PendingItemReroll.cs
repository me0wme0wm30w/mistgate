namespace Mistgate.Domain.Items;

/// <summary>
/// A rolled-but-not-yet-decided option change (CHANGE_* rolls, DECIDE_* keeps or discards it).
/// One pending roll per character and kind.
/// </summary>
public sealed class PendingItemReroll
{
    public long CharacterId { get; set; }
    public RerollKind Kind { get; set; }
    public long ItemUid { get; set; }
    public bool IsSpecial { get; set; }

    /// <summary>Rolled values: entries ';' separated, fields ':' separated (meaning depends on the kind).</summary>
    public string Payload { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
