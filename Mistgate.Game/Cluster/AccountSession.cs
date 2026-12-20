namespace Mistgate.Game.Cluster;

/// <summary>
/// Where an account is connected to a Gateway right now (store key ClusterKeys.Account, refreshed by the heartbeat).
/// </summary>
public sealed record AccountSession(string NodeId, long SessionId);
