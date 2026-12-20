using System.Collections.Concurrent;
using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary>
/// Sector grid of one zone, like the official server: square cells of STAGE.BlockSize world units on the X/Y plane;
/// a player sees its own cell and the 8 neighbours. Holds each player's <see cref="AoiView"/> and the last cell of every
/// non-player entity (to notice sector changes). Lock the grid instance while reading/changing views.
/// </summary>
public sealed class AoiGrid(float cellSize)
{
    /// <summary>Fallback when STAGE.BlockSize is missing (the most common value in the table).</summary>
    public const float DefaultCellSize = 6400;

    private readonly ConcurrentDictionary<long, AoiView> _views = new();
    private readonly ConcurrentDictionary<AoiKey, AoiCell> _cells = new();

    public float CellSize { get; } = cellSize > 0 ? cellSize : DefaultCellSize;

    public AoiCell CellOf(_vector3? position) =>
        position is null
            ? default
            : new((int)MathF.Floor(position.X / CellSize), (int)MathF.Floor(position.Y / CellSize));

    /// <summary>Whether something at <paramref name="otherPosition"/> is inside the view of something at <paramref name="position"/> (symmetric).</summary>
    public bool InView(_vector3? position, _vector3? otherPosition) => CellOf(position).IsNear(CellOf(otherPosition));

    public AoiView ViewOf(long characterId) => _views.GetOrAdd(characterId, _ => new AoiView());

    public AoiView? FindView(long characterId) => _views.GetValueOrDefault(characterId);

    public void DropView(long characterId) => _views.TryRemove(characterId, out _);

    /// <summary>Record the entity's current cell; true when it differs from the previous one (first sighting = false).</summary>
    public bool CellChanged(IWorldEntity entity)
    {
        var key = AoiKey.Of(entity);
        var current = CellOf(entity.Position);

        var changed = _cells.TryGetValue(key, out var previous) && previous != current;
        _cells[key] = current;

        return changed;
    }

    public void Forget(AoiKey key) => _cells.TryRemove(key, out _);
}
