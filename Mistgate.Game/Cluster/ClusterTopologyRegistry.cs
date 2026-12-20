using Mistgate.Config;

namespace Mistgate.Game.Cluster;

/// <summary>
/// This node's place in the cluster (ServerConfig.Cluster): its id, whether it is clustered at all, and what it hosts. A
/// single node (the default) hosts every world and the cross-server stages, so every check here is true and nothing
/// else changes.
/// </summary>
public sealed class ClusterTopologyRegistry(ServerConfig config)
{
    /// <summary>Heartbeat-refreshed entries live for this many missed beats.</summary>
    private const int MissedBeatsBeforeExpiry = 3;

    private string? _nodeId;

    /// <summary>More than one node may exist: shared state goes through the cluster store / bus.</summary>
    public bool Clustered => config.Cluster.Mode != ClusterMode.Single;

    public string NodeId => _nodeId ??= ConfiguredNodeId();

    public TimeSpan Heartbeat => TimeSpan.FromSeconds(Math.Max(1, config.Cluster.HeartbeatSeconds));

    /// <summary>
    /// Lifetime of heartbeat-refreshed entries (presence, account sessions, leases): three missed beats.
    /// </summary>
    public TimeSpan EntryTtl => Heartbeat * MissedBeatsBeforeExpiry;

    /// <summary>This node hosts the cross-server stages and the Domination server, and runs their jobs.</summary>
    public bool HostsCrossServer => !Clustered || config.Cluster.HostsCrossServer;

    /// <summary>
    /// Gateway of the Domination server: the cross-server node (ClusterSettings.ConquerHost/Port), else this node.
    /// </summary>
    public string ConquerHost => config.Cluster.ConquerHost is { Length: > 0 } host ? host : config.PublicHost;

    public int ConquerPort => config.Cluster.ConquerPort > 0 ? config.Cluster.ConquerPort : config.GatewayPort;

    /// <summary>This node hosts the world (players playing on it connect here).</summary>
    public bool HostsWorld(int worldId)
    {
        var hostedWorlds = config.Cluster.HostedWorlds;

        return !Clustered || hostedWorlds.Count == 0 || hostedWorlds.Contains(worldId);
    }

    /// <summary>
    /// The players playing on <paramref name="worldId"/> (home players and visitors) are all connected to this node: a
    /// hosted world, or the Domination world on the cross-server node.
    /// </summary>
    public bool HostsPlayWorld(int worldId) =>
        worldId == config.ConquerWorldId ? HostsCrossServer : HostsWorld(worldId);

    private string ConfiguredNodeId()
    {
        return config.Cluster.NodeId is { Length: > 0 } id
            ? id
            : $"{Environment.MachineName}-{Environment.ProcessId}";
    }
}
