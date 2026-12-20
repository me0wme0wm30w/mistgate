using Mistgate.Protocol;

namespace Mistgate.Game.Navigation;

/// <summary>No terrain data: straight lines everywhere, Z kept as given.</summary>
public sealed class StraightLineNavigation : INavigation
{
    public bool HasTerrain(int stageId) => false;

    public float? GroundZ(int stageId, float x, float y, float z) => null;

    public IReadOnlyList<_vector3>? FindPath(int stageId, _vector3 from, _vector3 to) => [to.Clone()];

    public bool Raycast(int stageId, _vector3 from, _vector3 to) => true;

    public _vector3? NearestWalkable(int stageId, _vector3 position) => position.Clone();
}
