using System.Text;
using Mistgate.Cluster;
using Mistgate.Cluster.Redis;
using Mistgate.Game.Auth;
using Mistgate.Game.Cluster;
using Mistgate.Game.WorldServers;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Cluster;

/// <summary>
/// The transport pieces without a game: message / value encoding, Redis naming, the in-process store semantics.
/// </summary>
public sealed class ClusterTransportTests
{
    [Fact]
    public void Packet_deliveries_survive_the_codec()
    {
        var delivery = new PacketDelivery("a", DeliveryTarget.World, [1, 2], 7, [3], 1234, [0, 1, 254, 255]);

        var decoded = ClusterCodec.FromBytes<PacketDelivery>(ClusterCodec.ToBytes(delivery))!;

        Assert.Equal(
            (delivery.FromNode, delivery.Target, delivery.WorldId, delivery.PacketId),
            (decoded.FromNode, decoded.Target, decoded.WorldId, decoded.PacketId));
        Assert.Equal(delivery.CharacterIds, decoded.CharacterIds);
        Assert.Equal(delivery.Except, decoded.Except);
        Assert.Equal(delivery.Body, decoded.Body);
    }

    [Fact]
    public void Stored_values_survive_the_codec()
    {
        var entry = new PresenceEntry(10, 11, "b", 12, 1, 900, 100004020, 55, 3, "Name");
        var transit = new WorldTransit(1, 2, TransServerType.Conquer, 900, 1_700_000_000);
        var ticket = new AuthTicket(1, null, new DateTime(2030, 1, 2, 3, 4, 5, DateTimeKind.Utc), 4);
        var load = new NodeLoad("a", 5, [new WorldLoad(1, 2, 3, 4)]);

        var decodedTicket = ClusterCodec.Decode<AuthTicket>(ClusterCodec.Encode(ticket))!;

        Assert.Equal(entry, ClusterCodec.Decode<PresenceEntry>(ClusterCodec.Encode(entry)));
        Assert.Equal(transit, ClusterCodec.Decode<WorldTransit>(ClusterCodec.Encode(transit)));
        Assert.Equal(ticket, decodedTicket);
        Assert.Equal(DateTimeKind.Utc, decodedTicket.ExpiresAt.Kind);
        Assert.Equal(load.Worlds, ClusterCodec.Decode<NodeLoad>(ClusterCodec.Encode(load))!.Worlds);
    }

    [Fact]
    public void World_visits_survive_the_codec()
    {
        var visit = new WorldVisit
        {
            CharacterId = 1,
            AccountId = 2,
            HomeWorldId = 3,
            TargetWorldId = 4,
            Kind = TransServerType.Expedition,
            EndsAt = 99,
            LifeCount = 2,
            AssassinMode = true,
            ReturnStageId = 5,
            ReturnX = 1.5f,
            ReturnY = -2.5f,
            ReturnZ = 3,
        };

        var decoded = ClusterCodec.Decode<WorldVisit>(ClusterCodec.Encode(visit))!;

        Assert.Equal(
            (1L, 4, TransServerType.Expedition, 99L, 2, true, 5, 1.5f, -2.5f),
            (decoded.CharacterId, decoded.TargetWorldId, decoded.Kind, decoded.EndsAt, decoded.LifeCount,
                decoded.AssassinMode, decoded.ReturnStageId, decoded.ReturnX, decoded.ReturnY));
    }

    [Fact]
    public void Redis_names_are_prefixed()
    {
        var names = new RedisNames("mistgate:");
        var unprefixed = new RedisNames("");

        Assert.Equal("mistgate:presence:5", names.Key(ClusterKeys.Presence(5)));
        Assert.Equal("mistgate:bus:node:b:packets", names.Channel(ClusterKeys.NodePackets("b")));
        Assert.Equal("ticket:AB", unprefixed.Key(ClusterKeys.Ticket("AB")));
    }

    [Fact]
    public async Task In_process_store_honours_ttl_and_ownership()
    {
        var clock = new ManualClock(DateTimeOffset.UnixEpoch);
        var store = new InProcessCluster(clock);

        await store.SetAsync("key", "v", TimeSpan.FromSeconds(10));
        Assert.False(await store.SetIfAbsentAsync("key", "w", TimeSpan.FromSeconds(10)));
        Assert.False(await store.ExtendIfMatchAsync("key", "w", TimeSpan.FromSeconds(10)));
        Assert.True(await store.ExtendIfMatchAsync("key", "v", TimeSpan.FromSeconds(20)));

        // Still there: the extension moved the expiry.
        clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal("v", await store.GetAsync("key"));

        // Expired now.
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Null(await store.GetAsync("key"));

        Assert.True(await store.SetIfAbsentAsync("key", "w", TimeSpan.FromSeconds(10)));
        Assert.False(await store.ReleaseIfMatchAsync("key", "v"));
        Assert.True(await store.ReleaseIfMatchAsync("key", "w"));

        await store.SetAsync("once", "x");
        Assert.Equal(new string?[] { "x", null }, await store.GetManyAsync(["once", "missing"]));
        Assert.Equal("x", await store.TakeAsync("once"));
        Assert.Null(await store.TakeAsync("once"));

        await store.HashSetAsync("hash", "field", "1");
        Assert.Equal("1", (await store.HashGetAllAsync("hash"))["field"]);
        Assert.True(await store.HashDeleteAsync("hash", "field"));
        Assert.Empty(await store.HashGetAllAsync("hash"));
    }

    [Fact]
    public async Task Typed_subscriptions_skip_foreign_payloads_and_stop_when_disposed()
    {
        var bus = new InProcessCluster();
        var received = new List<SessionKick>();
        var subscription = bus.Subscribe<SessionKick>("channel", kick =>
        {
            received.Add(kick);
            return Task.CompletedTask;
        });

        await bus.PublishAsync("channel", new SessionKick("a", 1, 2));
        await bus.PublishAsync("channel", Encoding.UTF8.GetBytes("not json"));
        subscription.Dispose();
        await bus.PublishAsync("channel", new SessionKick("a", 3, 4));

        Assert.Equal(new[] { new SessionKick("a", 1, 2) }, received);
    }
}
