using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Mistgate.GameData;

namespace Mistgate.Game.Navigation;

/// <summary>
/// Per-stage navmeshes (singleton). STAGE.NaviMeshId_Main -> NAVIMESH.Navimesh -> GameData/navmesh/&lt;file&gt;. Files are
/// loaded lazily on first use and shared by every stage that references them; a missing or broken file yields null
/// (callers fall back to straight-line behaviour). Thread-safe.
/// </summary>
public sealed class NavMeshRegistry
{
    private readonly ILogger<NavMeshRegistry> _log;
    private readonly string _dir;
    private readonly Dictionary<int, string> _stageFile = new();
    private readonly ConcurrentDictionary<string, Lazy<StageNavMesh?>> _meshes = new(StringComparer.OrdinalIgnoreCase);

    public NavMeshRegistry(GameTables data, ILogger<NavMeshRegistry> log)
    {
        _log = log;
        _dir = Path.Combine(AppContext.BaseDirectory, "GameData", "navmesh");

        var files = new Dictionary<int, string>();
        foreach (var row in data.Table("NAVIMESH").Rows)
        {
            if (row.Int("NaviMeshId") is var id and > 0 && row["Navimesh"] is { Length: > 0 } file)
            {
                files[id] = file;
            }
        }

        foreach (var row in data.Table("STAGE").Rows)
        {
            if (files.TryGetValue(row.Int("NaviMeshId_Main"), out var file))
            {
                _stageFile.TryAdd(row.Int("StageID"), file);
            }
        }

        var distinctFiles = _stageFile.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var present = distinctFiles.Count(file => File.Exists(Path.Combine(_dir, file)));

        log.LogInformation(
            "navmesh: {Stages} stages reference {Files} files ({Present} present in {Dir})",
            _stageFile.Count,
            distinctFiles.Count,
            present,
            _dir);
    }

    /// <summary>Stages whose navmesh is currently loaded.</summary>
    public IEnumerable<NavMeshInfo> Loaded =>
        _meshes.Values
            .Where(mesh => mesh.IsValueCreated && mesh.Value is not null)
            .Select(mesh => mesh.Value!.Info);

    /// <summary>NAVIMESH file name a stage uses, or null.</summary>
    public string? FileFor(int stageId) => _stageFile.GetValueOrDefault(stageId);

    /// <summary>True when the stage has a navmesh file on disk (does not load it).</summary>
    public bool Has(int stageId) => FileFor(stageId) is { } file && File.Exists(Path.Combine(_dir, file));

    /// <summary>The stage's navmesh, loading it on first use; null if the stage has none.</summary>
    public StageNavMesh? Get(int stageId)
    {
        if (FileFor(stageId) is not { } file)
        {
            return null;
        }

        var mesh = _meshes.GetOrAdd(
            file,
            name => new Lazy<StageNavMesh?>(() => Load(name), LazyThreadSafetyMode.ExecutionAndPublication));

        return mesh.Value;
    }

    private StageNavMesh? Load(string file)
    {
        var path = Path.Combine(_dir, file);
        if (!File.Exists(path))
        {
            _log.LogWarning("navmesh: {File} not found", path);
            return null;
        }

        try
        {
            var navMesh = NavMeshFile.Load(path, out var info);

            _log.LogInformation(
                "navmesh: loaded {File} ({Map}) tiles={Tiles} polys={Polys} in {Ms:F0} ms; "
                + "UE X[{X0:F0},{X1:F0}] Y[{Y0:F0},{Y1:F0}] Z[{Z0:F0},{Z1:F0}]",
                info.File,
                info.SourceMap,
                info.Tiles,
                info.Polys,
                info.LoadMs,
                info.MinX,
                info.MaxX,
                info.MinY,
                info.MaxY,
                info.MinZ,
                info.MaxZ);

            return new StageNavMesh(navMesh, info);
        }
        catch (Exception exception)
        {
            _log.LogError(exception, "navmesh: failed to load {File}", path);
            return null;
        }
    }
}
