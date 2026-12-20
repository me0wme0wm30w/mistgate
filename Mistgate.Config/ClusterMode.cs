namespace Mistgate.Config;

/// <summary>How server processes share state (ServerConfig.Cluster.Mode, config key Mistgate:Cluster:Mode).</summary>
public enum ClusterMode
{
    /// <summary>One process serves everything; shared state stays in memory (the default).</summary>
    Single,

    /// <summary>
    /// Several nodes share one PostgreSQL database and a Redis server (presence, tickets, transits, leases, message bus).
    /// </summary>
    Redis,
}
