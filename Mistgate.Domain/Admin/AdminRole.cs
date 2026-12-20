namespace Mistgate.Domain.Admin;

/// <summary>What an admin account may do in the operator panel; each role includes the ones below it.</summary>
public enum AdminRole
{
    /// <summary>Read-only: status, players, settings, schedules, the audit log.</summary>
    Viewer = 0,

    /// <summary>Viewer plus player actions (kick, ban, mute, mail, teleport), announcements and world events.</summary>
    Gamemaster = 1,

    /// <summary>Everything: settings, admin accounts, maintenance (graceful stop).</summary>
    Owner = 2,
}
