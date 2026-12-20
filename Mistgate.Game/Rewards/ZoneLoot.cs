namespace Mistgate.Game.Rewards;

/// <summary>What one character has received from kills in one zone since it entered it.</summary>
public sealed class ZoneLoot(long zoneUid)
{
    public long ZoneUid { get; } = zoneUid;

    /// <summary>Currency type -> amount received.</summary>
    public Dictionary<int, long> Costs { get; } = new();

    /// <summary>Item index -> count received (bag and overflow mail alike).</summary>
    public Dictionary<int, int> Items { get; } = new();

    public long Exp { get; set; }
}
