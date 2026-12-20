using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Updater.Installation;
using Mistgate.Updater.NavMesh.Models;
using Mistgate.Updater.Paks;

namespace Mistgate.Updater.NavMesh;

/// <summary>
/// Rebuilds the navmesh files whose maps changed (and those missing on disk), reading only the needed map files from the paks with
/// ranged requests. The staged set is the installed one with the rebuilt files replaced. Off unless <see cref="UpdaterSettings.NavMesh"/>.
/// </summary>
public sealed class NavMeshStage(PakOpener opener, UpdaterSettings settings, InstallationLayout layout, ILogger<NavMeshStage> log)
    : INavMeshStage
{
    public async Task<NavMeshStageResult> StageAsync(NavMeshStageRequest request, CancellationToken ct)
    {
        if (!settings.NavMesh)
        {
            return new NavMeshStageResult(false, request.InstalledPaks);
        }

        try
        {
            return await StageChangedAsync(request, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning("updater: navmesh not updated ({Error}); the installed navmesh files stay", e.Message);

            return new NavMeshStageResult(false, request.InstalledPaks);
        }
    }

    private async Task<NavMeshStageResult> StageChangedAsync(NavMeshStageRequest request, CancellationToken ct)
    {
        var key = PakKey.FromSettings(settings);
        var sources = NavMeshSources.Load(request.TablesDir);
        var needed = NavMeshBuilder.MapFiles(sources.Values.SelectMany(maps => maps)).ToHashSet(StringComparer.Ordinal);

        using var live = new ContentPaks(opener, key, request.Live.Location, request.Live.Paks, ct);
        using var installed = new ContentPaks(opener, key, request.InstalledLocation, request.InstalledPaks, ct);
        var changed = await MapChanges.FindAsync(installed, live, needed, settings.MaxParallelRequests, ct);

        var affected = sources
            .Where(source => source.Value.Count > 0)
            .Where(source => NavMeshBuilder.MapFiles(source.Value).Any(changed.Contains) || !IsInstalled(source.Key))
            .ToDictionary(source => source.Key, source => source.Value);

        if (affected.Count == 0)
        {
            log.LogInformation("updater: navmesh: no map changed");

            return new NavMeshStageResult(false, request.Live.Paks);
        }

        var built = await BuildAsync(affected, live, ct);

        return new NavMeshStageResult(built > 0, request.Live.Paks);
    }

    /// <summary>Builds the affected files into staging, then completes the staged set with the installed files. Returns how many were built.</summary>
    private async Task<int> BuildAsync(IReadOnlyDictionary<string, IReadOnlyList<string>> affected, ContentPaks live, CancellationToken ct)
    {
        var target = layout.Staged(InstallationLayout.NavMeshName);
        Directory.CreateDirectory(target);

        var missing = new List<string>();
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, settings.MaxParallelRequests), CancellationToken = ct };

        await Parallel.ForEachAsync(affected, options, async (source, token) =>
        {
            var data = await NavMeshBuilder.BuildAsync(source.Value, live, token);
            if (data is null)
            {
                lock (missing)
                {
                    missing.Add(source.Key);
                }

                return;
            }

            await File.WriteAllBytesAsync(Path.Combine(target, source.Key), data, token);
        });

        var built = affected.Count - missing.Count;
        LogBuilt(built, missing);

        if (built == 0)
        {
            Directory.Delete(target, recursive: true);
            return 0;
        }

        CopyUnchanged(target);
        return built;
    }

    private bool IsInstalled(string navMeshFile) => File.Exists(Path.Combine(layout.NavMesh, navMeshFile));

    private void CopyUnchanged(string target)
    {
        if (!Directory.Exists(layout.NavMesh))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(layout.NavMesh))
        {
            var staged = Path.Combine(target, Path.GetFileName(file));
            if (!File.Exists(staged))
            {
                File.Copy(file, staged);
            }
        }
    }

    private void LogBuilt(int built, List<string> missing)
    {
        log.LogInformation("updater: navmesh: {Built} file(s) rebuilt", built);

        if (missing.Count > 0)
        {
            missing.Sort(StringComparer.Ordinal);
            log.LogWarning(
                "updater: navmesh: {Count} file(s) have no map with a navmesh in the content paks and stay as installed: {Files}",
                missing.Count,
                string.Join(", ", missing.Take(10)));
        }
    }
}
