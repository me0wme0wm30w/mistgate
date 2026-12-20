using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Mistgate.Cluster;
using Mistgate.Game.Characters;
using Mistgate.Game.World;

namespace Mistgate.Game.Cluster;

/// <summary>
/// Who is online where, cluster-wide: one <see cref="PresenceEntry"/> per character in a zone, written when it enters a
/// zone (world entry, every warp), refreshed by the heartbeat (level, stage) with a TTL and withdrawn when it leaves.
/// Lookups answer from this node's world first and only ask the shared store for characters that are not here; a single
/// node never touches the store.
/// Restart: transient; rebuilt as characters enter zones again.
/// </summary>
public sealed class PresenceDirectoryRegistry(
    ClusterTopologyRegistry topology,
    IClusterStore store,
    WorldService world,
    ILogger<PresenceDirectoryRegistry> log)
{
    /// <summary>Character -> the value this node stored.</summary>
    private readonly ConcurrentDictionary<long, string> _written = new();

    /// <summary>The directory entry of a player of this node.</summary>
    public PresenceEntry EntryOf(PlayerEntity player)
    {
        return new PresenceEntry(
            player.CharacterId,
            player.Session.AccountId ?? 0,
            topology.NodeId,
            player.Session.Id,
            player.WorldId,
            PresenceService.PlayWorld(player),
            player.StageId,
            player.Level,
            player.ClassId,
            player.Name);
    }

    /// <summary>The entry of a character playing on this node (null = not here).</summary>
    public PresenceEntry? Local(long characterId) => world.Find(characterId) is { } player ? EntryOf(player) : null;

    /// <summary>A player entered a zone on this node.</summary>
    public async Task PublishAsync(PlayerEntity player)
    {
        if (!topology.Clustered)
        {
            return;
        }

        var value = ClusterCodec.Encode(EntryOf(player));
        _written[player.CharacterId] = value;

        await store.SetAsync(ClusterKeys.Presence(player.CharacterId), value, topology.EntryTtl);
    }

    /// <summary>
    /// A player left this node's world: drop its entry unless another node has written a newer one since.
    /// </summary>
    public async Task WithdrawAsync(PlayerEntity player)
    {
        if (!topology.Clustered || !_written.TryRemove(player.CharacterId, out var value))
        {
            return;
        }

        await store.ReleaseIfMatchAsync(ClusterKeys.Presence(player.CharacterId), value);
    }

    /// <summary>Where a character plays (this node first, then the cluster). Null = offline.</summary>
    public async Task<PresenceEntry?> LocateAsync(long characterId)
    {
        if (Local(characterId) is { } here)
        {
            return here;
        }

        return topology.Clustered ? await RemoteAsync(characterId) : null;
    }

    /// <summary>The cluster entry of a character that is not on this node (null = offline or on this node).</summary>
    public async Task<PresenceEntry?> RemoteAsync(long characterId)
    {
        if (!topology.Clustered)
        {
            return null;
        }

        var stored = await store.GetAsync(ClusterKeys.Presence(characterId));
        var entry = ClusterCodec.Decode<PresenceEntry>(stored);

        return entry is not null && entry.NodeId != topology.NodeId ? entry : null;
    }

    /// <summary>The online ones among <paramref name="characterIds"/>, by character id.</summary>
    public async Task<Dictionary<long, PresenceEntry>> LocateManyAsync(IEnumerable<long> characterIds)
    {
        var found = new Dictionary<long, PresenceEntry>();
        var missing = new List<long>();

        foreach (var id in characterIds.Distinct())
        {
            if (Local(id) is { } here)
            {
                found[id] = here;
            }
            else
            {
                missing.Add(id);
            }
        }

        if (!topology.Clustered || missing.Count == 0)
        {
            return found;
        }

        var values = await store.GetManyAsync(missing.Select(ClusterKeys.Presence).ToList());
        for (var i = 0; i < missing.Count; i++)
        {
            if (ClusterCodec.Decode<PresenceEntry>(values[i]) is { } entry && entry.NodeId != topology.NodeId)
            {
                found[missing[i]] = entry;
            }
        }

        return found;
    }

    /// <summary>
    /// Heartbeat: rewrite the entries of this node's players (fresh level / stage, new TTL), drop the ones that left.
    /// </summary>
    public async Task RefreshAsync()
    {
        if (!topology.Clustered)
        {
            return;
        }

        var online = world.Online.ToList();
        foreach (var player in online)
        {
            try
            {
                await PublishAsync(player);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "cluster: presence refresh of {Name} failed", player.Name);
            }
        }

        var here = online.Select(player => player.CharacterId).ToHashSet();
        var gone = _written.Keys.Where(id => !here.Contains(id)).ToList();

        foreach (var characterId in gone)
        {
            if (_written.TryRemove(characterId, out var value))
            {
                await store.ReleaseIfMatchAsync(ClusterKeys.Presence(characterId), value);
            }
        }
    }
}
