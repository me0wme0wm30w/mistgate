namespace Mistgate.Config;

/// <summary>
/// Horizontal scaling (ServerConfig.Cluster, config section Mistgate:Cluster). <see cref="ClusterMode.Single"/> (default)
/// keeps everything in this process. In <see cref="ClusterMode.Redis"/> several nodes serve one cluster: every node runs
/// the HTTP front, Front and Gateway; each world is hosted by exactly one node (players of a world, and visitors on it,
/// connect to that node's Gateway: WorldSettings.Host/Port), and one node hosts the cross-server stages (Domination).
/// Validation: <see cref="ClusterValidation"/>.
/// </summary>
public sealed class ClusterSettings
{
    public ClusterMode Mode { get; set; } = ClusterMode.Single;

    /// <summary>Unique name of this node in the cluster. Empty = machine name + process id.</summary>
    public string NodeId { get; set; } = "";

    /// <summary>
    /// StackExchange.Redis configuration string, e.g. "redis:6379" or "redis:6379,password=...,ssl=false".
    /// </summary>
    public string RedisConnectionString { get; set; } = "";

    /// <summary>Prefix of every Redis key and channel, so several clusters can share one Redis server.</summary>
    public string KeyPrefix { get; set; } = "mistgate:";

    /// <summary>Ids of the worlds (ServerConfig.Worlds) this node hosts. Empty = all of them.</summary>
    public List<int> HostedWorlds { get; set; } = [];

    /// <summary>
    /// This node hosts the cross-server stages (Domination server, shared expedition stages) and runs their jobs
    /// (guild war clock).
    /// </summary>
    public bool HostsCrossServer { get; set; } = true;

    /// <summary>
    /// Gateway host of the node hosting the Domination server. Empty = ServerConfig.PublicHost (this node).
    /// </summary>
    public string ConquerHost { get; set; } = "";

    /// <summary>Gateway port of the node hosting the Domination server. 0 = ServerConfig.GatewayPort.</summary>
    public int ConquerPort { get; set; }

    /// <summary>
    /// Seconds between heartbeats (presence, node load, leases). Entries expire after three missed beats.
    /// </summary>
    public int HeartbeatSeconds { get; set; } = 10;
}
