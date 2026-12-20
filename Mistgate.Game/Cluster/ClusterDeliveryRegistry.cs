using Google.Protobuf;
using Microsoft.Extensions.Logging;
using Mistgate.Cluster;
using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Cluster;

/// <summary>
/// Server-to-client packets for players on other nodes, over the cluster bus:
/// <list type="bullet">
/// <item><see cref="ForwardAsync"/>: one character, found in the presence directory, sent to its node's channel
/// (whispers, mail and friend notices, guild notices to one member...);</item>
/// <item><see cref="FanOutAsync"/>: a list of characters (clan / alliance / party members), one message every node
/// receives and hands to the ones it holds;</item>
/// <item><see cref="BroadcastAsync"/>: everyone, or everyone playing on one world (guild war and world
/// announcements).</item>
/// </list>
/// The sender always delivers to its own players first; receivers skip their own messages. A single node never
/// publishes anything.
/// </summary>
public sealed class ClusterDeliveryRegistry(
    ClusterTopologyRegistry topology,
    IClusterBus bus,
    WorldService world,
    PresenceDirectoryRegistry directory,
    AccountSessionRegistry sessions,
    GuildChatBacklogRegistry backlog,
    ILogger<ClusterDeliveryRegistry> log)
{
    private readonly List<IDisposable> _subscriptions = [];
    private int _started;

    /// <summary>
    /// Other nodes may exist (cluster mode): callers skip preparing cluster deliveries on a single node.
    /// </summary>
    public bool Active => topology.Clustered;

    /// <summary>
    /// Listen on this node's channels and the cluster-wide ones (idempotent; nothing for a single node).
    /// </summary>
    public void Start()
    {
        if (!topology.Clustered || Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        lock (_subscriptions)
        {
            _subscriptions.Add(bus.Subscribe<PacketDelivery>(ClusterKeys.NodePackets(topology.NodeId), DeliverAsync));
            _subscriptions.Add(bus.Subscribe<PacketDelivery>(ClusterKeys.Everyone, DeliverAsync));
            _subscriptions.Add(bus.Subscribe<SessionKick>(
                ClusterKeys.NodeKicks(topology.NodeId),
                sessions.OnKickAsync));
            _subscriptions.Add(bus.Subscribe<GuildChatLine>(ClusterKeys.GuildChat, OnGuildChatAsync));
        }
    }

    public void Stop()
    {
        lock (_subscriptions)
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }

            _subscriptions.Clear();
        }

        Interlocked.Exchange(ref _started, 0);
    }

    /// <summary>
    /// Send to a character playing on another node. False = not online anywhere else (or a single node).
    /// </summary>
    public async Task<bool> ForwardAsync(long characterId, PacketType id, IMessage message)
    {
        if (!topology.Clustered || await directory.RemoteAsync(characterId) is not { } presence)
        {
            return false;
        }

        var delivery = new PacketDelivery(
            topology.NodeId,
            DeliveryTarget.Characters,
            [characterId],
            0,
            [],
            (ushort)id,
            message.ToByteArray());

        await bus.PublishAsync(ClusterKeys.NodePackets(presence.NodeId), delivery);

        return true;
    }

    /// <summary>
    /// Send to those of <paramref name="characterIds"/> (none of them on this node) that play on other nodes.
    /// </summary>
    public Task FanOutAsync(
        IReadOnlyCollection<long> characterIds,
        PacketType id,
        IMessage message,
        IReadOnlyCollection<long>? except = null)
    {
        if (!topology.Clustered || characterIds.Count == 0)
        {
            return Task.CompletedTask;
        }

        var delivery = new PacketDelivery(
            topology.NodeId,
            DeliveryTarget.Characters,
            characterIds.ToArray(),
            0,
            except?.ToArray() ?? [],
            (ushort)id,
            message.ToByteArray());

        return bus.PublishAsync(ClusterKeys.Everyone, delivery);
    }

    /// <summary>
    /// Send to everyone on the other nodes (<paramref name="worldId"/> 0) or to everyone playing on a world. A world this
    /// node hosts has all its players here, so nothing is published for it.
    /// </summary>
    public Task BroadcastAsync(int worldId, PacketType id, byte[] body, IReadOnlyCollection<long>? except = null)
    {
        if (!topology.Clustered || (worldId != 0 && topology.HostsPlayWorld(worldId)))
        {
            return Task.CompletedTask;
        }

        var target = worldId == 0 ? DeliveryTarget.Everyone : DeliveryTarget.World;
        var delivery = new PacketDelivery(
            topology.NodeId,
            target,
            [],
            worldId,
            except?.ToArray() ?? [],
            (ushort)id,
            body);

        return bus.PublishAsync(ClusterKeys.Everyone, delivery);
    }

    /// <summary>A clan chat line was posted here: the other nodes add it to their clan chat backlog too.</summary>
    public Task ShareGuildChatAsync(long guildId, _chatting_header header, string message, int type)
    {
        if (!topology.Clustered)
        {
            return Task.CompletedTask;
        }

        var line = new GuildChatLine(topology.NodeId, guildId, header.ToByteArray(), message, type);

        return bus.PublishAsync(ClusterKeys.GuildChat, line);
    }

    private async Task DeliverAsync(PacketDelivery delivery)
    {
        if (delivery.FromNode == topology.NodeId)
        {
            return;
        }

        var except = delivery.Except.ToHashSet();
        var recipients = delivery.Target switch
        {
            DeliveryTarget.Characters => delivery.CharacterIds.Select(world.Find).OfType<PlayerEntity>(),
            DeliveryTarget.World => world.Online.Where(player => PresenceService.PlayWorld(player) == delivery.WorldId),
            _ => world.Online,
        };

        foreach (var player in recipients.Where(player => !except.Contains(player.CharacterId)).ToList())
        {
            try
            {
                await player.Session.SendAsync(delivery.PacketId, delivery.Body);
            }
            catch (Exception exception)
            {
                log.LogDebug(exception, "cluster: delivery of {Id} to {Name} failed", delivery.PacketId, player.Name);
            }
        }
    }

    private Task OnGuildChatAsync(GuildChatLine line)
    {
        if (line.FromNode != topology.NodeId)
        {
            var header = _chatting_header.Parser.ParseFrom(line.Header);
            backlog.Add(line.GuildId, header, line.Msg, line.Type);
        }

        return Task.CompletedTask;
    }
}
