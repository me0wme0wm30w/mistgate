using Mistgate.Protocol;

namespace Mistgate.Game.Navigation;

/// <summary>
/// <see cref="INavigation"/> backed by the stage navmeshes in <see cref="NavMeshRegistry"/>. Stages without a navmesh behave
/// like <see cref="StraightLineNavigation"/>.
/// </summary>
public sealed class NavMeshNavigation(NavMeshRegistry meshes) : INavigation
{
    private readonly StraightLineNavigation _fallback = new();

    public bool HasTerrain(int stageId) => meshes.Get(stageId) is not null;

    public float? GroundZ(int stageId, float x, float y, float z) =>
        meshes.Get(stageId) is { } mesh ? mesh.GroundZ(x, y, z) : null;

    public IReadOnlyList<_vector3>? FindPath(int stageId, _vector3 from, _vector3 to) =>
        meshes.Get(stageId) is { } mesh ? mesh.FindPath(from, to) : _fallback.FindPath(stageId, from, to);

    public bool Raycast(int stageId, _vector3 from, _vector3 to) =>
        meshes.Get(stageId) is not { } mesh || mesh.Raycast(from, to);

    public _vector3? NearestWalkable(int stageId, _vector3 position) =>
        meshes.Get(stageId) is { } mesh ? mesh.NearestWalkable(position) : _fallback.NearestWalkable(stageId, position);
}
