namespace Mistgate.Game.World;

/// <summary>What one player's client currently has spawned (APPEAR sent, no DISAPPEAR since). Guarded by the zone's <see cref="AoiGrid"/> lock.</summary>
public sealed class AoiView
{
    public HashSet<AoiKey> Known { get; } = [];
}
