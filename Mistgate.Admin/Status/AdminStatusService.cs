using System.Diagnostics;
using System.Reflection;
using Mistgate.Config;
using Mistgate.Game.Cluster;
using Mistgate.Game.Runtime;
using Mistgate.Game.Settings;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;

namespace Mistgate.Admin.Status;

/// <summary>Status of this node for the admin panel's dashboard.</summary>
public sealed class AdminStatusService(
    WorldService world,
    WorldRegistry worlds,
    ServerDrainRegistry drain,
    ClusterTopologyRegistry topology,
    GameSettingsRegistry settings,
    ServerConfig config)
{
    public AdminStatusView Current()
    {
        using var process = Process.GetCurrentProcess();
        var startedAt = process.StartTime.ToUniversalTime();
        var online = world.Online.ToList();

        var perWorld = worlds.All
            .Select(settings => new AdminWorldStatus(
                settings.Id,
                settings.Name,
                worlds.RegionOf(settings),
                settings.Open,
                online.Count(player => player.WorldId == settings.Id),
                worlds.RemoteOnline(settings.Id)))
            .ToList();

        var zones = world.Zones.ToList();

        return new AdminStatusView(
            Version(),
            topology.NodeId,
            config.Cluster.Mode.ToString(),
            startedAt,
            (long)(DateTime.UtcNow - startedAt).TotalSeconds,
            process.WorkingSet64,
            GC.GetTotalMemory(forceFullCollection: false),
            online.Count,
            perWorld,
            zones.Count,
            zones.Count(zone => !zone.Players.IsEmpty),
            drain.Draining,
            settings.States().Count(state => state.RestartPending));
    }

    private static string Version()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(AdminStatusService).Assembly;

        return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "unknown";
    }
}
