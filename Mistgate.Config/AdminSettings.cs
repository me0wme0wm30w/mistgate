namespace Mistgate.Config;

/// <summary>
/// The operator panel (ServerConfig.Admin, config section Mistgate:Admin): the web UI under /admin and its JSON API under
/// /admin/api, served by the HTTP port. Off by default. Even when enabled it only answers loopback clients unless
/// <see cref="AllowRemote"/> is set (put it behind a TLS reverse proxy then). The local stop path used by deploy
/// scripts (POST /admin/api/maintenance/stop with the stop token) is always available to loopback clients.
/// </summary>
public sealed class AdminSettings
{
    /// <summary>Serve the admin panel and API.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>Also accept admin requests from non-loopback addresses.</summary>
    public bool AllowRemote { get; set; } = false;

    /// <summary>
    /// One-time token that creates the first owner account while no admin account exists. Empty = a random token is
    /// generated at boot and written to the log.
    /// </summary>
    public string SetupToken { get; set; } = "";

    /// <summary>
    /// File holding the local stop token (generated at boot when missing). Empty = "admin.stop-token" next to the
    /// auth secret.
    /// </summary>
    public string StopTokenPath { get; set; } = "";

    /// <summary>Hours an admin sign-in stays valid without activity.</summary>
    public int SessionHours { get; set; } = 12;

    /// <summary>Sign-in attempts allowed per client address per minute.</summary>
    public int LoginAttemptsPerMinute { get; set; } = 5;
}
