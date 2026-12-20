namespace Mistgate.Game.Cluster;

/// <summary>
/// A node's heartbeat in the node table (ClusterKeys.Nodes): its per-world load at <see cref="At"/> (unix seconds).
/// </summary>
public sealed record NodeLoad(string NodeId, long At, List<WorldLoad> Worlds);
