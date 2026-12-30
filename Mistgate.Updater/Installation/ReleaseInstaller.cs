using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Updater.Installation.Models;
using Mistgate.Updater.Live;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.NavMesh;
using Mistgate.Updater.NavMesh.Models;
using Mistgate.Updater.Patches.Models;
using Mistgate.Updater.Policy;
using Mistgate.Updater.Policy.Enums;
using Mistgate.Updater.Policy.Models;
using Mistgate.Updater.Protocol;
using Mistgate.Updater.Protocol.Enums;
using Mistgate.Updater.Protocol.Models;
using Mistgate.Updater.Tables;

namespace Mistgate.Updater.Installation;

/// <summary>
/// One update run: finish any interrupted swap, read (or record) what is installed, check the live game, decide, stage the new set
/// in .update/staging and swap it into place. Whatever fails before the swap leaves the installed set untouched.
/// </summary>
public sealed class ReleaseInstaller(
    InstallationLayout layout,
    InstalledDataStore store,
    LiveReleaseSource liveSource,
    IProtocolVerifier protocol,
    TableStager tableStager,
    INavMeshStage navMesh,
    InstallationSwapper swapper,
    ILogger<ReleaseInstaller> log)
{
    /// <param name="completeNavMesh">
    /// Also when the installed data is current, build the navmesh files missing on disk (the harvest command); the boot-time run
    /// leaves current data alone.
    /// </param>
    public async Task RunAsync(ServerConfig cfg, CancellationToken ct, bool completeNavMesh = false)
    {
        swapper.RecoverInterrupted();

        var installed = await LoadInstalledAsync(cfg, ct);
        var live = await liveSource.GetAsync(ClientVersion.Parse(installed.ClientVersion), ct);

        var verdict = UpdatePolicy.IsNewClient(installed, live) ? protocol.Verify(live.Version) : null;
        var plan = UpdatePolicy.Decide(installed, live, verdict);
        log.LogInformation("updater: {Decision}: {Reason}", plan.Decision, plan.Reason);

        if (plan.Decision == UpdateDecision.Keep && verdict is { Status: not ProtocolStatus.Unchanged })
        {
            var report = PendingUpdateReport.Write(layout, installed, live, verdict);
            log.LogWarning(
                "updater: client {Version} needs tools/update and a rebuild before this server can follow it; see {Report}",
                live.Version,
                report);
        }

        if (plan.Decision == UpdateDecision.Apply || (plan.Decision == UpdateDecision.UpToDate && completeNavMesh))
        {
            await ApplyAsync(installed, live, plan, ct);
        }
    }

    /// <summary>The state file, or on the first run a description of the installed data, recorded right away.</summary>
    private async Task<InstalledData> LoadInstalledAsync(ServerConfig cfg, CancellationToken ct)
    {
        if (store.Load() is { } saved)
        {
            return saved;
        }

        var bootstrap = store.Bootstrap(cfg);

        // a first install knows no patch location yet: no installed content, so every map counts as changed
        IReadOnlyList<PatchFile> paks = bootstrap.PatchRootUrl.Length == 0 || bootstrap.PatchSubPath.Length == 0
            ? []
            : await liveSource.GetManifestAsync(bootstrap.Location, ct);
        var installed = bootstrap with { NavMeshPaks = paks };

        InstalledDataStore.Save(installed, layout.StateFile);
        log.LogInformation(
            "updater: recorded the installed data: client {Version}, data revision {Revision}, {Tables} tables, {Paks} content paks",
            installed.ClientVersion,
            installed.DataRevision,
            installed.Tables.Count,
            paks.Count);

        return installed;
    }

    private async Task ApplyAsync(InstalledData installed, LiveRelease live, UpdatePlan plan, CancellationToken ct)
    {
        DeleteDirectory(layout.Staging);

        var items = new List<string>();
        var tables = installed.Tables;

        if (plan.Tables)
        {
            tables = await tableStager.StageAsync(live, ct);
            items.Add(InstallationLayout.TablesName);
        }

        var tablesDir = plan.Tables ? layout.Staged(InstallationLayout.TablesName) : layout.Tables;
        var navMeshRequest = new NavMeshStageRequest(tablesDir, installed.Location, installed.NavMeshPaks, live);
        var navMeshResult = await navMesh.StageAsync(navMeshRequest, ct);

        if (navMeshResult.Staged)
        {
            items.Add(InstallationLayout.NavMeshName);
        }

        var updated = new InstalledData(
            live.Version.ToString(),
            live.DataInfo.Revision,
            live.Location.RootUrl,
            live.Location.SubPath,
            tables,
            navMeshResult.NavMeshPaks,
            DateTimeOffset.UtcNow);

        InstalledDataStore.Save(updated, layout.Staged(InstallationLayout.StateName));
        items.Add(InstallationLayout.StateName);

        swapper.Swap(items);

        DeleteDirectory(layout.Staging);
        DeleteDirectory(layout.Downloads);
    }

    private static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }
}
