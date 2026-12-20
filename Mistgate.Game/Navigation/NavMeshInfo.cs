
namespace Mistgate.Game.Navigation;

/// <summary>Summary of one loaded NAVIMESH_*.bin (for logs and /debug/nav).</summary>
public sealed record NavMeshInfo(
    string File,
    string SourceMap,
    int Tiles,
    int Polys,
    float TileSize,
    float AgentHeight,
    float AgentRadius,
    float AgentClimb,
    float MinX,
    float MaxX,
    float MinY,
    float MaxY,
    float MinZ,
    float MaxZ,
    double LoadMs);
