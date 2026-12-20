using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.NavMesh.Models;

/// <summary>
/// Input of a navmesh run: the tables the new set goes with, the manifest (and its location) the installed navmesh was built from,
/// and the live release.
/// </summary>
public sealed record NavMeshStageRequest(
    string TablesDir,
    PatchLocation InstalledLocation,
    IReadOnlyList<PatchFile> InstalledPaks,
    LiveRelease Live);
