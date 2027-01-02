using Microsoft.Extensions.DependencyInjection.Extensions;
using Mistgate.Cluster;
using Mistgate.Config;
using Mistgate.Game.Auth;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.GameData.Quests;
using Mistgate.Net.Crypto;

namespace Mistgate.Server;

/// <summary>
/// The game's service graph, shared by the host (Program) and the tests: static game tables, every *Service class under
/// Mistgate.Game (scoped: one per packet / request; <see cref="WorldService"/> excepted, a singleton) and every *Registry
/// under Mistgate.Game (singleton: shared in-memory game state), both discovered in the Mistgate.Game assembly by name, whatever
/// area folder they live in. The persistence provider (GameDbContext) is registered by the caller. GameTables /
/// QuestTable use TryAdd so a caller may supply already-loaded instances.
/// The cluster bus / store default to one in-process instance (a single node); the host registers Redis before this
/// for a cluster (Cluster.ClusterTransportRegistration) and the multi-node tests a hub shared by their nodes.
/// </summary>
public static class GameServiceRegistration
{
    public static IServiceCollection AddGameServer(this IServiceCollection services, ServerConfig config)
    {
        services.AddSingleton(config);
        services.TryAddSingleton<GameTables>();
        services.TryAddSingleton<QuestTable>();
        services.TryAddSingleton(provider => !string.IsNullOrWhiteSpace(config.PacketKeyHex) 
            ? PacketCipherKey.FromHex(config.PacketKeyHex)
            : PacketCipherKey.FromText(
            BuiltinStrings.English(provider.GetRequiredService<GameTables>(), BuiltinStrings.PacketKeyId)
            ?? throw new InvalidOperationException(
                $"packet cipher key: STRING_BUILTIN entry {BuiltinStrings.PacketKeyId} not found; populate GameData/tables")));

        services.TryAddSingleton<InProcessCluster>(_ => new InProcessCluster());
        services.TryAddSingleton<IClusterStore>(provider => provider.GetRequiredService<InProcessCluster>());
        services.TryAddSingleton<IClusterBus>(provider => provider.GetRequiredService<InProcessCluster>());
        services.TryAddSingleton<IRuntimeStateStore, DatabaseRuntimeStateStore>();

        // The clock the periodic game loops run on.
        services.TryAddSingleton(TimeProvider.System);

        AddGameAssemblyTypes(services);

        services.AddSingleton<AuthTickets>();
        services.AddSingleton<WorldService>();

        return services;
    }

    private static void AddGameAssemblyTypes(IServiceCollection services)
    {
        var gameAssembly = typeof(WorldService).Assembly;

        // The assembly is named after its root namespace.
        var gameNamespace = gameAssembly.GetName().Name!;

        var concreteClasses = gameAssembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .ToList();

        var scopedServices = concreteClasses
            .Where(type => IsUnder(type.Namespace, gameNamespace) && type.Name.EndsWith("Service"))
            .Where(type => type != typeof(WorldService));
        foreach (var serviceType in scopedServices)
        {
            services.AddScoped(serviceType);
        }

        var registries = concreteClasses
            .Where(type => IsUnder(type.Namespace, gameNamespace) && type.Name.EndsWith("Registry"));
        foreach (var registryType in registries)
        {
            services.AddSingleton(registryType);
            AddRuntimeStateRoles(services, registryType);
        }
    }

    /// <summary>A registry whose state survives restarts is also listed as such for the RuntimeStateRegistry.</summary>
    private static void AddRuntimeStateRoles(IServiceCollection services, Type registryType)
    {
        if (typeof(IRuntimeState).IsAssignableFrom(registryType))
        {
            services.AddSingleton(provider => (IRuntimeState)provider.GetRequiredService(registryType));
        }

        if (typeof(IRuntimeCheckpoint).IsAssignableFrom(registryType))
        {
            services.AddSingleton(provider => (IRuntimeCheckpoint)provider.GetRequiredService(registryType));
        }
    }

    private static bool IsUnder(string? typeNamespace, string root)
    {
        return typeNamespace is not null && (typeNamespace == root || typeNamespace.StartsWith(root + "."));
    }
}
