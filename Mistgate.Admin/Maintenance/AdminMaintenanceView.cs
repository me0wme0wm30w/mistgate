namespace Mistgate.Admin.Maintenance;

/// <summary>
/// The graceful stop: whether it was requested / the drain runs, players still online on this node and the grace period
/// they get to leave.
/// </summary>
public sealed record AdminMaintenanceView(bool Stopping, bool Draining, int PlayersOnline, int GraceSeconds);
