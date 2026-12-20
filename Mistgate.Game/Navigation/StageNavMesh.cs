using System.Collections.Concurrent;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using Mistgate.Protocol;

namespace Mistgate.Game.Navigation;

/// <summary>
/// One loaded navmesh. The <see cref="DtNavMesh"/> is immutable after load, so it is shared; <see cref="DtNavMeshQuery"/>
/// keeps per-search node pools and is NOT thread-safe, so queries are rented from a pool. All inputs/outputs are UE
/// world coordinates (cm, Z-up).
/// </summary>
public sealed class StageNavMesh
{
    private const int MaxPathPolys = 1024;
    private const int MaxStraight = 256;
    private const int MaxRaycastVisited = 64;
    private const int MaxFloorPolys = 64;

    /// <summary>Vertical half extent when looking for the floor under a point (cm).</summary>
    private const float GroundSearchUp = 2500f;

    /// <summary>Horizontal slack before a point counts as off the mesh (cm).</summary>
    private const float OffMeshSlack = 150f;

    /// <summary>Raycast end may lie this far beyond the hit edge and still count as visible (cm).</summary>
    private const float EdgeTolerance = 60f;

    /// <summary>Horizontal half extent when snapping a path or raycast end onto the mesh (cm).</summary>
    private const float SnapExtent = 300f;

    /// <summary>Horizontal half extent of the debug probe's nearest-polygon search (cm).</summary>
    private const float ProbeExtent = 500f;

    /// <summary>Horizontal half extent of the column whose floors <see cref="Floors"/> lists (cm).</summary>
    private const float FloorColumnExtent = 1f;

    private readonly DtNavMesh _nav;
    private readonly ConcurrentBag<DtNavMeshQuery> _queries = new();
    private readonly IDtQueryFilter _filter = new DtQueryDefaultFilter();

    public StageNavMesh(DtNavMesh navMesh, NavMeshInfo info)
    {
        _nav = navMesh;
        Info = info;
    }

    public NavMeshInfo Info { get; }

    /// <summary>Floor height under (x, y) closest to <paramref name="z"/> (multi-storey aware); null when off the mesh.</summary>
    public float? GroundZ(float x, float y, float z)
    {
        var query = Rent();
        try
        {
            return GroundZ(query, NavAxis.ToRecast(x, y, z));
        }
        finally
        {
            Return(query);
        }
    }

    /// <summary>Closest walkable point to <paramref name="position"/> within the search box, or null.</summary>
    public _vector3? NearestWalkable(_vector3 position, float horizontal = 500f, float vertical = 2500f)
    {
        var query = Rent();
        try
        {
            var extents = NavAxis.Extents(horizontal, vertical);
            var status = query.FindNearestPoly(NavAxis.ToRecast(position), extents, _filter, out var polyRef, out var point, out _);

            return status.Succeeded() && polyRef != 0 ? NavAxis.ToUe(point) : null;
        }
        finally
        {
            Return(query);
        }
    }

    /// <summary>
    /// True when a walker can go in a straight line from <paramref name="from"/> to <paramref name="to"/> on the mesh
    /// (no wall / edge in between; Detour raycast is 2.5D, so this is also the attack line-of-sight test).
    /// </summary>
    public bool Raycast(_vector3 from, _vector3 to)
    {
        var query = Rent();
        try
        {
            var start = NavAxis.ToRecast(from);
            if (!Nearest(query, start, out var startRef, out var startPoint))
            {
                return false;
            }

            var end = NavAxis.ToRecast(to);
            Span<long> visited = stackalloc long[MaxRaycastVisited];
            var status = query.Raycast(startRef, startPoint, end, _filter, out var hitT, out _, visited, out _, visited.Length);

            if (status.Failed())
            {
                return false;
            }

            // hitT is float.MaxValue when the end was reached
            if (hitT >= 1f)
            {
                return true;
            }

            // tolerate an end point just past the mesh border (players standing on an edge)
            var dx = end.X - startPoint.X;
            var dz = end.Z - startPoint.Z;
            var length = MathF.Sqrt(dx * dx + dz * dz);

            return (1f - hitT) * length <= EdgeTolerance;
        }
        finally
        {
            Return(query);
        }
    }

    /// <summary>Corner waypoints (UE coords, excluding the start). Null when either end is off the mesh or unreachable.</summary>
    public IReadOnlyList<_vector3>? FindPath(_vector3 from, _vector3 to)
    {
        var query = Rent();
        try
        {
            var start = NavAxis.ToRecast(from);
            var end = NavAxis.ToRecast(to);

            if (!Nearest(query, start, out var startRef, out var startPoint)
                || !Nearest(query, end, out var endRef, out var endPoint))
            {
                return null;
            }

            var path = new long[MaxPathPolys];
            var status = query.FindPath(startRef, endRef, startPoint, endPoint, _filter, path, out var pathCount, path.Length);

            // a partial path means the goal is not reachable
            if (status.Failed() || pathCount == 0 || path[pathCount - 1] != endRef)
            {
                return null;
            }

            var corners = new DtStraightPath[MaxStraight];
            status = query.FindStraightPath(
                startPoint,
                endPoint,
                path,
                pathCount,
                corners,
                out var cornerCount,
                corners.Length,
                0);

            if (status.Failed() || cornerCount == 0)
            {
                return null;
            }

            var result = new List<_vector3>(cornerCount);
            for (var i = 1; i < cornerCount; i++)
            {
                result.Add(NavAxis.ToUe(corners[i].pos));
            }

            if (result.Count == 0)
            {
                result.Add(NavAxis.ToUe(endPoint));
            }

            return result;
        }
        finally
        {
            Return(query);
        }
    }

    /// <summary>Details for the debug endpoint: every floor under (x, y) plus the nearest polygon.</summary>
    public (float[] Floors, long NearestRef, _vector3? NearestPoint, bool OverPoly) Probe(float x, float y, float z)
    {
        var query = Rent();
        try
        {
            var point = NavAxis.ToRecast(x, y, z);
            var floors = Floors(query, point).OrderByDescending(height => height).ToArray();

            var extents = NavAxis.Extents(ProbeExtent, GroundSearchUp);
            var status = query.FindNearestPoly(point, extents, _filter, out var polyRef, out var nearest, out var overPoly);
            var found = status.Succeeded();

            return (floors, found ? polyRef : 0, found && polyRef != 0 ? NavAxis.ToUe(nearest) : null, overPoly);
        }
        finally
        {
            Return(query);
        }
    }

    private float? GroundZ(DtNavMeshQuery query, RcVec3f point)
    {
        float? best = null;
        foreach (var height in Floors(query, point))
        {
            if (best is null || Math.Abs(height - point.Y) < Math.Abs(best.Value - point.Y))
            {
                best = height;
            }
        }

        if (best is not null)
        {
            return best;
        }

        // just off an edge (e.g. a spawn point a bit outside the mesh): use the nearest point's height
        var extents = NavAxis.Extents(OffMeshSlack, GroundSearchUp);
        var status = query.FindNearestPoly(point, extents, _filter, out var polyRef, out var nearest, out _);

        return status.Succeeded() && polyRef != 0 ? nearest.Y : null;
    }

    /// <summary>Heights (recast Y = UE Z) of every polygon whose footprint contains the point.</summary>
    private List<float> Floors(DtNavMeshQuery query, RcVec3f point)
    {
        var refs = new long[MaxFloorPolys];
        var extents = NavAxis.Extents(FloorColumnExtent, GroundSearchUp);
        var status = query.QueryPolygons(point, extents, _filter, refs, out var count, refs.Length);

        var result = new List<float>(count);
        if (status.Failed())
        {
            return result;
        }

        for (var i = 0; i < count; i++)
        {
            if (query.GetPolyHeight(refs[i], point, out var height).Succeeded())
            {
                result.Add(height);
            }
        }

        return result;
    }

    private bool Nearest(DtNavMeshQuery query, RcVec3f point, out long polyRef, out RcVec3f nearest)
    {
        var extents = NavAxis.Extents(SnapExtent, GroundSearchUp);
        var status = query.FindNearestPoly(point, extents, _filter, out polyRef, out nearest, out _);

        return status.Succeeded() && polyRef != 0;
    }

    private DtNavMeshQuery Rent() => _queries.TryTake(out var query) ? query : new DtNavMeshQuery(_nav);

    private void Return(DtNavMeshQuery query) => _queries.Add(query);
}
