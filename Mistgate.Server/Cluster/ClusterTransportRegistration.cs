using Mistgate.Cluster;
using Mistgate.Cluster.Redis;
using Mistgate.Config;

namespace Mistgate.Server.Cluster;

/// <summary>
/// The cluster transport of the host. <see cref="ClusterMode.Single"/>: nothing here (GameServiceRegistration falls
/// back
/// to the in-process bus / store and no heartbeat runs, so a single node behaves exactly as before).
/// <see cref="ClusterMode.Redis"/>: one Redis connection serves as bus and store, and <see cref="ClusterHeartbeat"/>
/// joins
/// the cluster on startup.
/// </summary>
public static class ClusterTransportRegistration
{
    public static IServiceCollection AddClusterTransport(this IServiceCollection services, ServerConfig config)
    {
        if (config.Cluster.Mode != ClusterMode.Redis)
        {
            return services;
        }

        services.AddSingleton(_ => RedisCluster.Connect(
            config.Cluster.RedisConnectionString,
            config.Cluster.KeyPrefix));
        services.AddSingleton<IClusterStore>(provider => provider.GetRequiredService<RedisCluster>());
        services.AddSingleton<IClusterBus>(provider => provider.GetRequiredService<RedisCluster>());
        services.AddHostedService<ClusterHeartbeat>();

        return services;
    }
}
