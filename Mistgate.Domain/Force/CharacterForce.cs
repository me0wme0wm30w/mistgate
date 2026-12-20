namespace Mistgate.Domain.Force;

/// <summary>A learned force panel (CHARACTER_FORCE.ForcePanelID) and its level (CHARACTER_FORCE_LEVEL).</summary>
public sealed class CharacterForce
{
    public long CharacterId { get; set; }
    public int ForceId { get; set; }
    public int Level { get; set; } = 1;

    /// <summary>Unix seconds when a running upgrade (hard training) finishes; 0 = none running.</summary>
    public int UpgradeTime { get; set; }
}
