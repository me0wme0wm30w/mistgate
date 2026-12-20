using Mistgate.Protocol;

namespace Mistgate.Game.Navigation;

/// <summary>
/// Ground / path queries per stage, used by monster movement and spawn placement. The default
/// <see cref="StraightLineNavigation"/> knows nothing about the terrain; a navmesh implementation (NAVIMESH_*.bin)
/// replaces it through <see cref="NavigationRegistry.Current"/>.
/// </summary>
public interface INavigation
{
    /// <summary>True when the implementation knows real terrain (ground Z, walls) for the stage.</summary>
    bool HasTerrain(int stageId);

    /// <summary>Ground height under (x, y) near <paramref name="z"/>, or null when unknown / off the mesh.</summary>
    float? GroundZ(int stageId, float x, float y, float z);

    /// <summary>Waypoints from <paramref name="from"/> to <paramref name="to"/> (excluding the start), or null if unreachable.</summary>
    IReadOnlyList<_vector3>? FindPath(int stageId, _vector3 from, _vector3 to);

    /// <summary>Line of sight / walkable straight segment between two points.</summary>
    bool Raycast(int stageId, _vector3 from, _vector3 to);

    /// <summary>Closest walkable point to <paramref name="position"/> (snapping spawns onto the mesh), or null when none is near.</summary>
    _vector3? NearestWalkable(int stageId, _vector3 position);
}
