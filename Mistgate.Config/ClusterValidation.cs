namespace Mistgate.Config;

/// <summary>
/// Startup checks of the cluster settings (ServerConfig.Cluster). The single-node default always passes. In cluster
/// mode the database must be PostgreSQL (one SQLite file cannot be shared), every node must read the same auth.secret
/// file (tickets issued by one node are verified by another), and the hosting layout must be consistent as far as one
/// node can see it. That each world is hosted by exactly one node is enforced at run time by the world claims
/// (Game.Cluster.ClusterNodeRegistry).
/// </summary>
public static class ClusterValidation
{
    public static List<string> Errors(ServerConfig config)
    {
        var cluster = config.Cluster;
        var errors = new List<string>();

        if (cluster.Mode == ClusterMode.Single)
        {
            return errors;
        }

        if (config.DatabaseProvider != DatabaseProvider.Postgres)
        {
            errors.Add("Cluster:Mode Redis needs DatabaseProvider Postgres "
                + "(a SQLite file cannot be shared by several nodes)");
        }

        if (string.IsNullOrWhiteSpace(cluster.RedisConnectionString))
        {
            errors.Add("Cluster:RedisConnectionString is empty");
        }

        if (string.IsNullOrWhiteSpace(config.AuthSecretPath))
        {
            errors.Add("AuthSecretPath must name the auth.secret file shared by every node "
                + "(a generated per-node secret breaks tickets across nodes)");
        }

        if (cluster.HeartbeatSeconds <= 0)
        {
            errors.Add("Cluster:HeartbeatSeconds must be positive");
        }

        AddHostingErrors(config, errors);

        if (!cluster.HostsCrossServer && string.IsNullOrWhiteSpace(cluster.ConquerHost))
        {
            errors.Add("Cluster:HostsCrossServer is false but Cluster:ConquerHost is empty: "
                + "Domination players would be sent to this node");
        }

        return errors;
    }

    private static void AddHostingErrors(ServerConfig config, List<string> errors)
    {
        var hostedWorlds = config.Cluster.HostedWorlds;
        var configuredWorlds = config.Worlds.Select(world => world.Id).ToHashSet();
        if (configuredWorlds.Count == 0)
        {
            configuredWorlds.Add(WorldSettings.DefaultId);
        }

        foreach (var worldId in hostedWorlds.Where(id => !configuredWorlds.Contains(id)))
        {
            errors.Add($"Cluster:HostedWorlds lists world {worldId}, which is not in Worlds");
        }

        if (hostedWorlds.Count == 0)
        {
            return;
        }

        var remoteWorldsWithoutHost = config.Worlds
            .Where(world => !hostedWorlds.Contains(world.Id) && string.IsNullOrWhiteSpace(world.Host));

        foreach (var world in remoteWorldsWithoutHost)
        {
            errors.Add($"world {world.Id} is hosted by another node but has no Host: clients would be sent to this node");
        }
    }
}
