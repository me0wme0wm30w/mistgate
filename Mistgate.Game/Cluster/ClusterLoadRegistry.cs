using Mistgate.Cluster;
using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;

namespace Mistgate.Game.Cluster;

/// <summary>
/// Per-world population of the other nodes (server list congestion, expedition / Domination visitor caps): every
/// heartbeat a node writes its own <see cref="NodeLoad"/> to the node table and reads the others'. Entries older than
/// three heartbeats (a node that stopped) are ignored. A single node has no other nodes: every remote count is 0.
/// Restart: transient; read again from the node table by the heartbeat.
/// </summary>
public sealed class ClusterLoadRegistry(ClusterTopologyRegistry topology, IClusterStore store, WorldService world)
{
    private volatile Dictionary<int, WorldLoad> _remote = [];

    public int RemoteOnline(int worldId) => _remote.TryGetValue(worldId, out var load) ? load.Online : 0;

    public int RemoteVisitors(int worldId, TransServerType kind)
    {
        if (!_remote.TryGetValue(worldId, out var load))
        {
            return 0;
        }

        return kind switch
        {
            TransServerType.Conquer => load.Conquer,
            TransServerType.Expedition => load.Expedition,
            _ => 0,
        };
    }

    /// <summary>This node's load: players by the world they play on, visits by target world and kind.</summary>
    public NodeLoad Local(IEnumerable<WorldVisit> visits)
    {
        var online = world.Online
            .GroupBy(PresenceService.PlayWorld)
            .ToDictionary(group => group.Key, group => group.Count());
        var visiting = visits.ToList();

        var worldIds = online.Keys
            .Concat(visiting.Select(visit => visit.TargetWorldId))
            .Distinct()
            .OrderBy(id => id);

        var loads = worldIds
            .Select(id => new WorldLoad(
                id,
                online.GetValueOrDefault(id),
                visiting.Count(visit => visit.TargetWorldId == id && visit.Kind == TransServerType.Expedition),
                visiting.Count(visit => visit.TargetWorldId == id && visit.Kind == TransServerType.Conquer)))
            .ToList();

        return new NodeLoad(topology.NodeId, UnixTime.Now, loads);
    }

    /// <summary>Heartbeat: publish this node's load, then re-read every live node's.</summary>
    public async Task BeatAsync(IEnumerable<WorldVisit> visits)
    {
        if (!topology.Clustered)
        {
            return;
        }

        await store.HashSetAsync(ClusterKeys.Nodes, topology.NodeId, ClusterCodec.Encode(Local(visits)));

        var freshSince = UnixTime.Now - (long)topology.EntryTtl.TotalSeconds;
        var totals = new Dictionary<int, WorldLoad>();

        foreach (var (node, json) in await store.HashGetAllAsync(ClusterKeys.Nodes))
        {
            if (node == topology.NodeId || ClusterCodec.Decode<NodeLoad>(json) is not { } nodeLoad)
            {
                continue;
            }

            if (nodeLoad.At < freshSince)
            {
                continue;
            }

            foreach (var load in nodeLoad.Worlds)
            {
                totals[load.WorldId] = totals.TryGetValue(load.WorldId, out var total) ? Add(total, load) : load;
            }
        }

        _remote = totals;
    }

    /// <summary>Leave the node table (clean shutdown).</summary>
    public Task LeaveAsync()
    {
        return topology.Clustered
            ? store.HashDeleteAsync(ClusterKeys.Nodes, topology.NodeId)
            : Task.CompletedTask;
    }

    private static WorldLoad Add(WorldLoad total, WorldLoad load)
    {
        return new WorldLoad(
            load.WorldId,
            total.Online + load.Online,
            total.Expedition + load.Expedition,
            total.Conquer + load.Conquer);
    }
}
