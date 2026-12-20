namespace Mistgate.Config;

/// <summary>
/// Client game data updater (ServerConfig.Updater, config section Mistgate:Updater). When enabled, the server checks the
/// official live game on boot, before any game data is loaded, and moves GameData/tables (and optionally
/// GameData/navmesh) to the live data revision. A new client version is only followed when its protocol is verified
/// unchanged (<see cref="ClientExePath"/>). Off by default: the server then serves exactly the data on disk and the
/// configured versions.
/// </summary>
public sealed class UpdaterSettings
{
    /// <summary>Run the updater on boot. Needs a writable GameData folder (see DEPLOY.md for Docker).</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// The live bootstrap document an unmodified client reads (one setting per client version). Operator setting with no
    /// default: the updater does nothing until it is set.
    /// </summary>
    public string EnvUrl { get; set; } = "";

    /// <summary>
    /// Store type sent first in the version check (XSOLLA, GOOGLE_PLAY, APPLE_STORE, STEAM ...). The live service
    /// rejects some stores until their build is registered, so GOOGLE_PLAY and APPLE_STORE are tried next; every store
    /// shares one patch path.
    /// </summary>
    public string StoreType { get; set; } = "XSOLLA";

    /// <summary>
    /// The executable of an installed, already updated client (read only). Needed to follow a new client version: the
    /// protocol definitions shipped with it are compared with the ones the server was built with. Empty = new client
    /// versions are never applied.
    /// </summary>
    public string ClientExePath { get; set; } = "";

    /// <summary>
    /// AES-256 key of the content paks, 64 hex characters. Operator-supplied; <see cref="PakAesKeyFile"/> wins when set.
    /// </summary>
    public string PakAesKey { get; set; } = "";

    /// <summary>File holding the pak key as hex (e.g. a Docker secret). Empty = <see cref="PakAesKey"/>.</summary>
    public string PakAesKeyFile { get; set; } = "";

    /// <summary>
    /// Also rebuild GameData/navmesh files whose map paks changed (only the needed map files are downloaded).
    /// </summary>
    public bool NavMesh { get; set; } = false;

    /// <summary>
    /// Optional folder of already downloaded paks (e.g. a client's Patches), used read-only when a pak matches the
    /// manifest.
    /// </summary>
    public string LocalPaksDir { get; set; } = "";

    /// <summary>Upper bound for the whole boot-time run; on expiry the server boots on the data it has.</summary>
    public int TimeoutMinutes { get; set; } = 30;

    /// <summary>Per request: time to the response headers, and the longest pause while a body is streaming.</summary>
    public int RequestTimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Attempts per request (at least 2) before the run gives up; an interrupted download resumes where it stopped.
    /// </summary>
    public int Attempts { get; set; } = 3;

    /// <summary>
    /// Concurrent requests while reading pak indexes and map files (navmesh only; everything else is sequential).
    /// </summary>
    public int MaxParallelRequests { get; set; } = 4;
}
