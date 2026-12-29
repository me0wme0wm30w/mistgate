using Mistgate.Cluster;
using Mistgate.Config;
using Mistgate.Game;
using Mistgate.Game.Auth;
using Mistgate.Game.Characters;
using Mistgate.Game.Cluster;
using Mistgate.Game.GuildWars;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Cluster;

/// <summary>
/// The default single node: everything is hosted here, nothing goes over the cluster bus, behaviour is as before
/// clustering.
/// </summary>
public sealed class SingleNodeTests
{
    /// <summary>The cross-server Domination world.</summary>
    private const int DominationWorld = 900;

    [GameDataFact]
    public async Task A_single_node_hosts_everything_and_holds_every_lease()
    {
        await using var server = await TestServer.StartAsync();
        var topology = server.Get<ClusterTopologyRegistry>();
        var leases = server.Get<ClusterLeaseRegistry>();

        Assert.False(topology.Clustered);
        Assert.True(
            topology.HostsWorld(1)
            && topology.HostsWorld(123)
            && topology.HostsCrossServer
            && topology.HostsPlayWorld(DominationWorld));

        Assert.True(await leases.RunExclusiveAsync("any-job", () => Task.CompletedTask));
        Assert.True(leases.Holds("anything"));

        // No store traffic for leases.
        Assert.Null(await server.Get<IClusterStore>().GetAsync(ClusterKeys.Lease("any-job")));
    }

    [GameDataFact]
    public async Task A_single_node_never_publishes_on_the_bus()
    {
        await using var server = await TestServer.StartAsync();
        var hub = server.Get<InProcessCluster>();
        var published = 0;

        Task Count(byte[] _)
        {
            published++;
            return Task.CompletedTask;
        }

        var nodeId = server.Get<ClusterTopologyRegistry>().NodeId;
        using var everyone = hub.Subscribe(ClusterKeys.Everyone, Count);
        using var guildChat = hub.Subscribe(ClusterKeys.GuildChat, Count);
        using var node = hub.Subscribe(ClusterKeys.NodePackets(nodeId), Count);

        var meId = await server.CreateCharacterAsync();
        var me = server.Connect(meId);
        await me.EnterWorldAsync(ClusterNodes.Stage, 0, 0);
        var offline = await server.CreateCharacterAsync();
        var sent = true;

        await me.RunAsync<PresenceService>(async (presence, _) =>
        {
            sent = await presence.SendAsync(
                offline,
                PacketType.WorldClientNotifyFriendDel,
                new WORLD_CLIENT_NOTIFY_FRIEND_DEL());
            await presence.SendManyAsync(
                [offline, meId],
                PacketType.WorldClientFriendEnterNotify,
                new WORLD_CLIENT_FRIEND_ENTER_NOTIFY());
        });
        var world = server.Get<WorldService>();
        await world.SendAllAsync(PacketType.WorldClientNtfStrongPointStatus, new WORLD_CLIENT_NTF_STRONG_POINT_STATUS());
        await world.SendToAsync(offline, PacketType.WorldClientNotifyFriendDel, new WORLD_CLIENT_NOTIFY_FRIEND_DEL());

        // Offline, as before.
        Assert.False(sent);
        Assert.Equal(0, published);
        Assert.Single(me.Received<WORLD_CLIENT_FRIEND_ENTER_NOTIFY>(PacketType.WorldClientFriendEnterNotify));
        Assert.Single(me.Received<WORLD_CLIENT_NTF_STRONG_POINT_STATUS>(PacketType.WorldClientNtfStrongPointStatus));

        // No presence directory, but local lookups work.
        Assert.Null(await server.Get<IClusterStore>().GetAsync(ClusterKeys.Presence(meId)));
        Assert.Equal(meId, (await server.Get<PresenceDirectoryRegistry>().LocateAsync(meId))?.CharacterId);
    }

    [GameDataFact]
    public async Task Tickets_stay_one_shot_and_expire_with_their_lifetime()
    {
        await using var server = await TestServer.StartAsync();
        var tickets = server.Get<AuthTickets>();
        var key = await tickets.IssueAsync(5, 6, 1);

        var ticket = await tickets.RedeemAsync(key);

        Assert.Equal((5L, 6L, 1), (ticket!.AccountId, ticket.CharacterId!.Value, ticket.WorldId));
        Assert.True(ticket.ExpiresAt > DateTime.UtcNow.AddMinutes(4));
        Assert.Null(await tickets.RedeemAsync(key));
        Assert.Null(await tickets.RedeemAsync(""));

        // The stateless check is unchanged.
        Assert.True(tickets.Verify(key, 5, 6, 1, TimeSpan.FromMinutes(1)));
    }

    [GameDataFact]
    public async Task Transits_and_visits_behave_as_before()
    {
        await using var server = await TestServer.StartAsync();
        var worlds = server.Get<WorldRegistry>();

        await worlds.IssueTransitAsync(new WorldTransit(8, 80, TransServerType.Return, 1, UnixTime.Now));

        Assert.Equal(80, (await worlds.TransitOfAsync(8))?.CharacterId);
        Assert.NotNull(await worlds.TakeTransitAsync(8));
        Assert.Null(await worlds.TransitOfAsync(8));

        var staleIssuedAt = UnixTime.Now - WorldRegistry.TransitSeconds - 1;
        await worlds.IssueTransitAsync(new WorldTransit(9, 90, TransServerType.Return, 1, staleIssuedAt));

        Assert.Null(await worlds.TransitOfAsync(9));

        var visit = new WorldVisit
        {
            CharacterId = 81,
            AccountId = 8,
            HomeWorldId = 1,
            TargetWorldId = DominationWorld,
            Kind = TransServerType.Conquer,
        };
        await worlds.BeginVisitAsync(visit);

        Assert.Same(visit, worlds.VisitOf(81));
        Assert.Same(visit, await worlds.AdoptVisitAsync(81));
        Assert.Equal(1, worlds.VisitorCount(DominationWorld, TransServerType.Conquer));
        Assert.Same(visit, await worlds.EndVisitAsync(81));
        Assert.Null(await server.Get<IClusterStore>().GetAsync(ClusterKeys.Visit(81)));
    }

    [GameDataFact]
    public async Task Gateways_are_this_node_unless_configured()
    {
        await using var server = await TestServer.StartAsync();
        var config = server.Get<ServerConfig>();
        var worlds = server.Get<WorldRegistry>();
        var thisNode = (config.PublicHost, config.GatewayPort);

        Assert.Equal(thisNode, (worlds.HostOf(config.ConquerWorldId), worlds.PortOf(config.ConquerWorldId)));
        Assert.Equal(thisNode, (worlds.HostOf(worlds.Default.Id), worlds.PortOf(worlds.Default.Id)));
        Assert.Equal(0, worlds.RemoteOnline(worlds.Default.Id));
    }

    [Fact]
    public void Cluster_settings_are_validated()
    {
        Assert.Empty(ClusterValidation.Errors(new ServerConfig()));

        var sqlite = new ServerConfig { Cluster = new ClusterSettings { Mode = ClusterMode.Redis } };
        var errors = ClusterValidation.Errors(sqlite);
        Assert.Contains(errors, error => error.Contains("Postgres"));
        Assert.Contains(errors, error => error.Contains("RedisConnectionString"));
        Assert.Contains(errors, error => error.Contains("AuthSecretPath"));

        var good = ClusterNodes.Config("a", ClusterNodes.WorldA, crossServer: true);
        good.DatabaseProvider = DatabaseProvider.Postgres;
        good.AuthSecretPath = "/run/secrets/auth_secret";
        good.Cluster.RedisConnectionString = "redis:6379";
        Assert.Empty(ClusterValidation.Errors(good));

        good.Cluster.HostedWorlds = [3];
        good.Cluster.HostsCrossServer = false;
        good.Cluster.ConquerHost = "";
        good.Worlds[0].Host = "";
        var bad = ClusterValidation.Errors(good);
        Assert.Contains(bad, error => error.Contains("world 3"));
        Assert.Contains(bad, error => error.Contains("world 1 is hosted by another node"));
        Assert.Contains(bad, error => error.Contains("ConquerHost"));
    }
}
