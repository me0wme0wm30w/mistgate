namespace Mistgate.Game.World;

/// <summary>One sector of a stage's AOI grid (cell coordinates = floor(world X|Y / STAGE.BlockSize)).</summary>
public readonly record struct AoiCell(int X, int Y)
{
    /// <summary>Same sector or one of the 8 around it.</summary>
    public bool IsNear(AoiCell other) => Math.Abs(X - other.X) <= 1 && Math.Abs(Y - other.Y) <= 1;
}
