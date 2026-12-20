using System.Globalization;
using Mistgate.Config;
using Mistgate.Game.Navigation;
using Mistgate.Protocol;

namespace Mistgate.Server.Http.Debug;

/// <summary>
/// GET /debug/nav?stage=100004010&amp;x=29868&amp;y=74042&amp;z=9044[&amp;tx=..&amp;ty=..&amp;tz=..] -> navmesh probe
/// (UE coords): ground Z, every floor under the point, nearest walkable point; with a target also raycast + path.
/// Mapped only when ServerConfig.Developer.DebugRoutes is on.
/// </summary>
public sealed class NavDebugEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        if (!app.ServiceProvider.GetRequiredService<ServerConfig>().Developer.DebugRoutes)
        {
            return;
        }

        app.MapGet("/debug/nav", Probe);
    }

    private static IResult Probe(HttpRequest req, NavMeshRegistry meshes, NavigationRegistry navigation)
    {
        var stage = int.TryParse(req.Query["stage"], out var parsedStage) ? parsedStage : 0;
        var point = QueryPoint(req, "x", "y", "z");
        var file = meshes.FileFor(stage);
        var navigationName = navigation.Current.GetType().Name;

        var mesh = meshes.Get(stage);
        if (mesh is null)
        {
            return Results.Json(new { stage, file, loaded = false, navigation = navigationName });
        }

        var (floors, nearestRef, nearest, over) = mesh.Probe(point.X, point.Y, point.Z);
        var toTarget = req.Query.ContainsKey("tx") ? ProbeTarget(req, mesh, point) : null;

        return Results.Json(new
        {
            stage,
            file,
            loaded = true,
            navigation = navigationName,
            mesh = mesh.Info,
            query = Coordinates(point),
            groundZ = mesh.GroundZ(point.X, point.Y, point.Z),
            floors,
            nearestPoly = nearestRef,
            nearest = nearest is null ? null : Coordinates(nearest),
            overPoly = over,
            target = toTarget,
        });
    }

    private static object ProbeTarget(HttpRequest req, StageNavMesh mesh, _vector3 point)
    {
        var target = QueryPoint(req, "tx", "ty", "tz");
        var path = mesh.FindPath(point, target);

        return new
        {
            raycast = mesh.Raycast(point, target),
            path = path?.Select(Coordinates).ToArray(),
            pathLength = path is null ? (float?)null : Length(point, path),
        };
    }

    private static _vector3 QueryPoint(HttpRequest req, string xKey, string yKey, string zKey)
    {
        return new _vector3 { X = QueryFloat(req, xKey), Y = QueryFloat(req, yKey), Z = QueryFloat(req, zKey) };
    }

    private static float QueryFloat(HttpRequest req, string key)
    {
        var parsed = float.TryParse(req.Query[key], NumberStyles.Float, CultureInfo.InvariantCulture, out var value);

        return parsed ? value : 0;
    }

    private static float[] Coordinates(_vector3 vector) => [vector.X, vector.Y, vector.Z];

    private static float Length(_vector3 from, IReadOnlyList<_vector3> path)
    {
        var length = 0f;
        var previous = from;
        foreach (var next in path)
        {
            var dx = next.X - previous.X;
            var dy = next.Y - previous.Y;
            var dz = next.Z - previous.Z;
            length += MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            previous = next;
        }

        return length;
    }
}
