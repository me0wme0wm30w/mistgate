using Mistgate.Protocol;

namespace Mistgate.Game.Combat;

/// <summary>Ground-plane geometry of entity positions (X/Y; height is ignored).</summary>
public static class PlanarMath
{
    public static float Dist(_vector3 from, _vector3 to)
    {
        var dx = from.X - to.X;
        var dy = from.Y - to.Y;

        return MathF.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Facing from <paramref name="from"/> to <paramref name="to"/> in degrees.</summary>
    public static float Yaw(_vector3 from, _vector3 to) =>
        MathF.Atan2(to.Y - from.Y, to.X - from.X) * 180f / MathF.PI;
}
