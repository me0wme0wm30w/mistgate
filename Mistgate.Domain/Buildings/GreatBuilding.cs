namespace Mistgate.Domain.Buildings;

/// <summary>A character's great building (GREAT_BUILDING): open state, upgrade progress and harvest time.</summary>
public sealed class GreatBuilding
{
    public long CharacterId { get; set; }
    public int BuildingUid { get; set; }
    public bool Opened { get; set; }
    public int Level { get; set; }

    /// <summary>Unix seconds when a running upgrade finishes; 0 = none.</summary>
    public long UpgradeEndAt { get; set; }

    public long LastHarvestTime { get; set; }
    public int TreasureCount { get; set; }
}
