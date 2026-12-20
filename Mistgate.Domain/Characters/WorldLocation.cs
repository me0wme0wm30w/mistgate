namespace Mistgate.Domain.Characters;

/// <summary>Where the character stands: STAGE.StageID + world coordinates (UE units).</summary>
public sealed class WorldLocation
{
    public int StageId { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
}
