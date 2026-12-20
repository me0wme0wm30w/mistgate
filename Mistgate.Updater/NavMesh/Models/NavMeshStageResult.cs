using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.NavMesh.Models;

/// <summary>Whether a new navmesh set was staged, and the content manifest the navmesh set corresponds to after this run.</summary>
public sealed record NavMeshStageResult(bool Staged, IReadOnlyList<PatchFile> NavMeshPaks);
