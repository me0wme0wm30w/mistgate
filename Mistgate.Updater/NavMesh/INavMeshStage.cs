using Mistgate.Updater.NavMesh.Models;

namespace Mistgate.Updater.NavMesh;

/// <summary>Stages the navmesh files whose maps changed in the live release (GameData/.update/staging/navmesh).</summary>
public interface INavMeshStage
{
    /// <summary>Never throws except on cancellation: a navmesh failure keeps the installed files and only costs a warning.</summary>
    Task<NavMeshStageResult> StageAsync(NavMeshStageRequest request, CancellationToken ct);
}
