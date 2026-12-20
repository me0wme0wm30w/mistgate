
namespace Mistgate.Game.Navigation;

/// <summary>
/// Holds the active <see cref="INavigation"/> (singleton). Defaults to the navmesh implementation
/// (<see cref="NavMeshNavigation"/>, GameData/navmesh/NAVIMESH_*.bin), which itself behaves like
/// <see cref="StraightLineNavigation"/> on stages without a navmesh. Can be swapped (tests).
/// </summary>
public sealed class NavigationRegistry(NavMeshRegistry meshes)
{
    private volatile INavigation _current = new NavMeshNavigation(meshes);

    public INavigation Current
    {
        get => _current;
        set => _current = value ?? new StraightLineNavigation();
    }
}
