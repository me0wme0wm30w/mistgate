namespace Mistgate.Config;

/// <summary>
/// Test and debugging switches (ServerConfig.Developer, config section Mistgate:Developer). None of them is official
/// behaviour; all are off by default and meant for test instances and events.
/// </summary>
public sealed class DeveloperSettings
{
    /// <summary>
    /// Accept GM slash commands in chat (/money, /mail ...; see Game.Gamemaster.GamemasterCommandService). Enable on test
    /// instances only.
    /// </summary>
    public bool GamemasterCommands { get; set; } = false;

    /// <summary>
    /// Expedition (Server Visit) window override: true = open all day instead of the SYSTEM_DATA window
    /// (Server_Visit_Open_Hour:Open_Min for Server_Visit_Keep_Time seconds).
    /// </summary>
    public bool ExpeditionAlwaysOpen { get; set; } = false;

    /// <summary>
    /// Guild war overrides applied when the war clock starts (Game.GuildWars.GuildWarRegistry): entries
    /// "Kind[:site[:round[:battleMinutes[:readyMinutes]]]]", Kind = Tournament, Sabuk, Siege, StrongPoint, Plunder,
    /// DarkAltar (e.g. "Tournament:1:1:30:1" opens tournament round 1 now: 1 min ready, 30 min battle). The official
    /// calendars come from the client tables; the admin API and the GM /war command do the same at run time.
    /// </summary>
    public List<string> GuildWarForceStart { get; set; } = [];

    /// <summary>
    /// Not official: a gear-independent damage floor against monsters (MaxHP / (4 + 2 * (grade - 1)) per hit), so
    /// normal monsters die in a few hits whatever the gear. Off = damage purely from stats and the SYSTEM_DATA rules.
    /// </summary>
    public bool MonsterDamageFloor { get; set; } = false;

    /// <summary>
    /// Accept the Front logins this server cannot verify: CLIENT_FRONT_AUTH_LOGIN (an SDK id token, logged in by its
    /// e-mail / user id) and CLIENT_FRONT_AUTH_LOGIN_TEST (any e-mail). Anyone could log in as anyone with them; test
    /// instances only. Off = only CLIENT_FRONT_SERVICE_AUTH with a PlayerKey this server handed out.
    /// </summary>
    public bool UnverifiedFrontLogins { get; set; } = false;

    /// <summary>
    /// Map the /debug/* HTTP routes (navmesh probe ...). They answer anyone who reaches the HTTP port; test instances only.
    /// Read when the routes are mapped at start-up.
    /// </summary>
    public bool DebugRoutes { get; set; } = false;
}
