using DotRecast.Core.Numerics;
using Mistgate.Protocol;

namespace Mistgate.Game.Navigation;

/// <summary>
/// UE (Z-up, left-handed, cm) &lt;-&gt; Recast/Detour (Y-up, cm) conversion, identical to UE's Unreal2RecastPoint:
/// recast = (-ue.X, ue.Z, -ue.Y). No scaling: the client's baked tiles are already in centimetres.
/// </summary>
public static class NavAxis
{
    public static RcVec3f ToRecast(float x, float y, float z) => new(-x, z, -y);

    public static RcVec3f ToRecast(_vector3 position) => new(-position.X, position.Z, -position.Y);

    /// <summary>Half extents given as (horizontal, vertical) in UE terms.</summary>
    public static RcVec3f Extents(float horizontal, float vertical) => new(horizontal, vertical, horizontal);

    public static _vector3 ToUe(RcVec3f point) => new() { X = -point.X, Y = -point.Z, Z = point.Y };
}
