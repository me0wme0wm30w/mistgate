namespace Mistgate.Game.Warp;

/// <summary>
/// Destination of a warp: STAGE id, world position, facing yaw and the WARP_LOCATION id (0 = free position).
/// </summary>
public sealed record WarpTarget(int StageId, float X, float Y, float Z, float Yaw = 0, int LocationId = 0)
{
    /// <summary>
    /// Leaving an instance: <see cref="WarpService.WarpAsync"/> goes to the saved escape position instead when one
    /// exists.
    /// </summary>
    public bool PreferEscape { get; init; }

    /// <summary>
    /// Private instance zone to arrive in (Game.Instances; 0 = the stage's shared zone). Sent as
    /// WARP_READY.zone_unique.
    /// </summary>
    public long ZoneUid { get; init; }
}
