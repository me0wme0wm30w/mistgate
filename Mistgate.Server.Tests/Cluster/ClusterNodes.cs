using Microsoft.Extensions.Time.Testing;
using Mistgate.Cluster;
using Mistgate.Config;
using Mistgate.Server.Tests.Infrastructure;

namespace Mistgate.Server.Tests.Cluster;

/// <summary>
/// Two cluster nodes on one in-process hub and one shared database: node "a" hosts world 1 and the cross-server stages,
/// node "b" hosts world 2. Worlds point at the node addresses the way an operator configures them.
/// </summary>
public sealed class ClusterNodes : IAsyncDisposable
{
    public const int WorldA = 1;
    public const int WorldB = 2;
    public const string HostA = "10.0.0.1";
    public const string HostB = "10.0.0.2";
    public const int PortA = 7101;
    public const int PortB = 7102;

    /// <summary>An open-world stage with table data (StoryQuests.Stage).</summary>
    public const int Stage = 100004020;

    /// <summary>The nodes' shared store and bus; its entries expire only when a test moves <see cref="HubClock"/>.</summary>
    public InProcessCluster Hub { get; }

    public FakeTimeProvider HubClock { get; } = new(DateTimeOffset.UtcNow);

    private ClusterNodes() => Hub = new InProcessCluster(HubClock);

    public string Database { get; } = $"cluster-{Guid.NewGuid():N}";
    public TestServer A { get; private set; } = null!;

    public TestServer B { get; private set; } = null!;

    public static async Task<ClusterNodes> StartAsync()
    {
        var nodes = new ClusterNodes();
        nodes.A = await TestServer.StartNodeAsync(Config("a", WorldA, crossServer: true), nodes.Hub, nodes.Database);
        nodes.B = await TestServer.StartNodeAsync(Config("b", WorldB, crossServer: false), nodes.Hub, nodes.Database);

        return nodes;
    }

    /// <summary>The configuration of a node hosting <paramref name="world"/> (every node lists both worlds).</summary>
    public static ServerConfig Config(string node, int world, bool crossServer) => new()
    {
        Worlds =
        [
            new WorldSettings { Id = WorldA, Name = "One", Host = HostA, Port = PortA },
            new WorldSettings { Id = WorldB, Name = "Two", Host = HostB, Port = PortB },
        ],
        Cluster = new ClusterSettings
        {
            Mode = ClusterMode.Redis,
            NodeId = node,
            HostedWorlds = [world],
            HostsCrossServer = crossServer,
            ConquerHost = HostA,
            ConquerPort = PortA,
        },
    };

    public async ValueTask DisposeAsync()
    {
        await A.DisposeAsync();
        await B.DisposeAsync();
    }
}
