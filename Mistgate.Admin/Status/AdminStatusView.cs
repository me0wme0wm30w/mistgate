namespace Mistgate.Admin.Status;

/// <summary>The server at a glance (this node): version, uptime, memory, players, zones, drain and settings state.</summary>
public sealed record AdminStatusView(
    string Version,
    string NodeId,
    string ClusterMode,
    DateTime StartedAt,
    long UptimeSeconds,
    long WorkingSetBytes,
    long ManagedHeapBytes,
    int PlayersOnline,
    IReadOnlyList<AdminWorldStatus> Worlds,
    int Zones,
    int ZonesWithPlayers,
    bool Draining,
    int SettingsPendingRestart);
