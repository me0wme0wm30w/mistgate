namespace Mistgate.Config;

public sealed class ServerConfig
{
    /// <summary>
    /// Address handed to clients for every socket/URL. 127.0.0.1 for localhost, the VPS IP otherwise.
    /// </summary>
    public string PublicHost { get; set; } = "127.0.0.1";

    public int HttpPort { get; set; } = 8080;

    public int FrontPort { get; set; } = 7000;

    public int GatewayPort { get; set; } = 7100;

    /// <summary>Base URL of our HTTP services as the client reaches them.</summary>
    public string HttpBase => $"http://{PublicHost}:{HttpPort}";

    /// <summary>"host:port" of the Front server as advertised in the version check.</summary>
    public string FrontAddress => $"{PublicHost}:{FrontPort}";

    /// <summary>
    /// Database engine: <see cref="Config.DatabaseProvider.Sqlite"/> (default, single file) or
    /// <see cref="Config.DatabaseProvider.Postgres"/>.
    /// </summary>
    public DatabaseProvider DatabaseProvider { get; set; } = DatabaseProvider.Sqlite;

    /// <summary>
    /// EF Core connection string for <see cref="DatabaseProvider"/>: SQLite "Data Source=mistgate.db" (default), PostgreSQL
    /// "Host=postgres;Port=5432;Database=mistgate;Username=mistgate" (password inline or from <see cref="DatabasePasswordFile"/>).
    /// </summary>
    public string ConnectionString { get; set; } = "Data Source=mistgate.db";

    /// <summary>
    /// PostgreSQL only: file holding the database password (e.g. a Docker secret); overrides Password in the
    /// connection string.
    /// </summary>
    public string DatabasePasswordFile { get; set; } = "";

    /// <summary>
    /// File with the 32-byte secret that signs login / reconnect tickets (Game.Auth.AuthTickets), e.g. a Docker secret.
    /// Empty = "auth.secret" next to the SQLite database (created on first start), or in the working directory for
    /// PostgreSQL.
    /// </summary>
    public string AuthSecretPath { get; set; } = "";

    /// <summary>
    /// Horizontal scaling: single node (default) or several nodes sharing Redis + PostgreSQL.
    /// See <see cref="ClusterSettings"/>.
    /// </summary>
    public ClusterSettings Cluster { get; set; } = new();

    /// <summary>
    /// Worlds served by this process (server list, per-world characters/zones/chat/rankings/clans). Empty = one world,
    /// <see cref="WorldSettings.DefaultId"/> "<see cref="WorldSettings.DefaultName"/>" in the first of <see cref="Regions"/>. Duplicate ids are ignored
    /// (config binding appends).
    /// </summary>
    public List<WorldSettings> Worlds { get; set; } = [];

    /// <summary>
    /// World id of the Domination (conquer) server: the cross-server world players reach with "Domination Server".
    /// Its STAGE.IsConquestServer stages are shared by every world. Official value is server-side; must not collide
    /// with a world id.
    /// </summary>
    public int ConquerWorldId { get; set; } = 900;

    /// <summary>Display name of the Domination server.</summary>
    public string ConquerWorldName { get; set; } = "Domination";

    /// <summary>
    /// Domination server rounds, "HH:mm-HH:mm" in content-clock time (see <see cref="ContentClockUtcOffsetHours"/>),
    /// one entry per round, end may be 24:00. The official schedule is server-side (not in the client tables);
    /// Conquer_Server_Enter_Count entries are granted per round. Empty = one round covering the whole day.
    /// </summary>
    public List<string> ConquerRounds { get; set; } = [];

    /// <summary>
    /// UTC offset (hours) of the clock the tables' schedule hours are written in (SYSTEM_DATA.Server_Visit_Open_Hour,
    /// ConquerRounds). The official servers use each region's local time; 0 = UTC.
    /// </summary>
    public int ContentClockUtcOffsetHours { get; set; } = 0;

    /// <summary>
    /// Expedition destinations: true = every other open world of the same region (official pairs worlds of one server
    /// group each season, which is server-side); the list also marks each destination with expedition_destination.
    /// </summary>
    public bool ExpeditionAnyWorldOfRegion { get; set; } = true;

    /// <summary>
    /// Extra STAGE ids shared by all worlds besides STAGE.IsConquestServer = 1 / stage types Conquer, ServerVisit,
    /// BattleField.
    /// </summary>
    public List<int> CrossServerStages { get; set; } = [];

    /// <summary>
    /// Client versions listed in the bootstrap document's BaseSetting (key = MajorVersion.MinorVersion.PatchVersion).
    /// </summary>
    public List<string> ClientVersions { get; set; } = [];

    /// <summary>
    /// Also emit the bootstrap document's "OverrideSetting" (takes precedence over BaseSetting in the client).
    /// </summary>
    public bool UseOverrideSetting { get; set; } = false;

    /// <summary>Service login flag in the bootstrap document (true = the PC service login flow).</summary>
    public bool ServiceLogin { get; set; } = true;

    /// <summary>
    /// Prefix of the service setting field names in the bootstrap document (the client reads
    /// "&lt;prefix&gt;ServiceLogin", "&lt;prefix&gt;ServiceUrl" and "&lt;prefix&gt;ServiceVersion"). Operator setting, no default:
    /// it must match what the client expects, or the client cannot find the version check.
    /// </summary>
    public string BootstrapFieldPrefix { get; set; } = "";

    /// <summary>
    /// Root of the content CDN the client downloads its patches from, announced in the version check. Clients download
    /// straight from it; the server never relays content. Operator setting (no default); the updater fills it in.
    /// </summary>
    public string PatchRootUrl { get; set; } = "";

    /// <summary>
    /// Live CDN path of the current content patch ("resource/&lt;data revision&gt;/&lt;hash&gt;/"), set in appsettings
    /// or by the updater.
    /// </summary>
    public string PatchSubPath { get; set; } = "";

    /// <summary>
    /// Boot-time client data updater (off by default). When it has installed newer data, its state file supplies the
    /// client version (put first in <see cref="ClientVersions"/>) and <see cref="PatchSubPath"/>.
    /// See <see cref="UpdaterSettings"/>.
    /// </summary>
    public UpdaterSettings Updater { get; set; } = new();

    /// <summary>
    /// Restarts without loss: snapshots of live game state, periodic checkpoints and the graceful stop (drain).
    /// See <see cref="RuntimeStateSettings"/>.
    /// </summary>
    public RuntimeStateSettings RuntimeState { get; set; } = new();

    /// <summary>Region keys the client expects in FrontServerList / MaintenanceList / IsGameJoinList.</summary>
    public List<string> Regions { get; set; } = ["ASIA1", "ASIA2", "ASIA3", "NA1", "EU1", "SA1", "INMENA1"];

    /// <summary>Regions listed in MaintenanceList / IsGameJoinList (live lists more than FrontServerList).</summary>
    public List<string> StatusRegions { get; set; } =
    [
        "ASIA1", "NA1", "EU1", "SA1", "INMENA1", "ASIA2", "ASIA3", "ASIA4", "ASIA5", "ASIA6", "ASIA7", "NA2", "SA2",
    ];

    /// <summary>isGuestLoginAllowed in the version check (enables the client's guest login path).</summary>
    public bool GuestLoginAllowed { get; set; } = true;

    /// <summary>
    /// Character level cap of this world, raised by the operator over time like the official servers do (the client
    /// tables only hold the class start cap CLASS.InitMaxLevel and the absolute CLASS.MaxLevel; the live cap is
    /// server-side). 0 = CLASS.MaxLevel. Values are clamped to CLASS.MaxLevel.
    /// </summary>
    public int LevelCap { get; set; }

    /// <summary>
    /// Hour (UTC, 0-23) of the daily content reset (Game.Time.ResetClockRegistry); the weekly reset happens at the same
    /// hour on SYSTEM_DATA.WEEKLY_SETTLEMENT_WEEKDAY (0 = Monday). 0 matches the UTC-midnight day checks the content
    /// services already use; the tables' own server-local hour is 5 (DUNGEON_TICKET.ResetTimeHour).
    /// </summary>
    public int DailyResetHourUtc { get; set; } = 0;

    /// <summary>
    /// Rounding of BuffTimeAlignType 1 buffs (only the Mission Tags) to the daily reset at
    /// <see cref="DailyResetHourUtc"/>: Before = the reset on or before the nominal end, After = on or after it.
    /// An operator choice: BuffTimeAlignType is a server-only column and the official direction is server-side and
    /// undocumented. Default Before.
    /// </summary>
    public BuffAlignRounding BuffAlignRounding { get; set; } = BuffAlignRounding.Before;

    /// <summary>
    /// Distance (cm) within which party members share a kill's EXP and see its loot. The official range is server-side;
    /// 0 = "in view" (the killer's 3x3 STAGE.BlockSize sectors, what the client shows).
    /// </summary>
    public float PartyShareRange { get; set; } = 0;

    /// <summary>
    /// World / event bosses (EVENT_TIMELINE SpawnBossID): how many of the top contribution ranks (a party counts as one
    /// rank) each receive a roll of the boss's drop. Default 1: the boss loot goes to the top contributor, not the last hit.
    /// </summary>
    public int BossDropRanks { get; set; } = 1;

    /// <summary>World / event bosses: how many contribution ranks the ranking replies list.</summary>
    public int BossContributionListSize { get; set; } = 50;

    /// <summary>
    /// World / event bosses: minutes the final ranking of a killed boss stays viewable in its zone. A boss whose appearance
    /// would have lasted longer keeps its ranking until that appearance ends.
    /// </summary>
    public int BossResultMinutes { get; set; } = 10;

    /// <summary>
    /// Guild coop bosses: minutes a summoned boss stays before it leaves when it is not killed (the tables leave this
    /// to the server). A boss that leaves is gone with the summon it used.
    /// </summary>
    public int GuildCoopBossMinutes { get; set; } = 30;

    /// <summary>
    /// Dead Valley Cintamani Stones: which stone stands on a stone spot, by MONSTER id and relative weight (re-rolled every
    /// time a stone appears). The tables name the stones but not their mix; the default favours the small stones.
    /// </summary>
    public Dictionary<string, int> DeadValleyStoneMix { get; set; } = new()
    {
        ["1440001"] = 50,
        ["1440002"] = 30,
        ["1440003"] = 15,
        ["1440004"] = 5,
    };

    /// <summary>Seconds after a Dead Valley Cintamani Stone is destroyed until a new one stands on its spot.</summary>
    public int DeadValleyStoneRespawnSeconds { get; set; } = 60;

    /// <summary>
    /// Mail items that do not fit in a full bag (loot, shop, event, pass, dungeon rewards) instead of dropping them,
    /// using the MAIL_PRESET of SYSTEM_DATA.Mail_Inven_Full_System, like the official server. Off = the bag grows past
    /// its size.
    /// </summary>
    public bool MailOnFullBag { get; set; } = true;

    /// <summary>
    /// Guild tournament / sabuk entry needs at least this many guilds or the cycle is cancelled.
    /// 0 = GUILD_TOURNAMENT_INFO.GuildEntryNumber_Min for the tournament; operator-forced rounds
    /// (<see cref="DeveloperSettings.GuildWarForceStart"/>, /war) always accept 2.
    /// </summary>
    public int GuildTournamentMinGuilds { get; set; } = 0;

    /// <summary>
    /// Where the siege capture point (GUILD_WAR_SIEGE.CaptureId_SiegeWin) stands on the siege stage, "(X=..,Y=..,Z=..)".
    /// The official spot is server-side spawn data: no client table or map marker has it. Default: the main-hall
    /// courtyard of Bicheon castle, in front of the hall gate on the castle axis.
    /// </summary>
    public string SiegeCaptureLocation { get; set; } = "(X=-1250,Y=-9300,Z=560)";

    /// <summary>
    /// Inferred: the siege calendar counts GUILD_WAR_SIEGE.AuctionExtensionTimeMinute as a fixed auction-extension
    /// window (status 2) before AuctionEndRunTimeMinute runs, which puts the ready phase at Sunday 21:50 and the battle
    /// at 22:00 like every other war. Off = AuctionEndRunTimeMinute runs straight from the auction end (battle Sunday
    /// 16:00).
    /// </summary>
    public bool SiegeCountAuctionExtension { get; set; } = true;

    /// <summary>
    /// Inferred: length of the siege ready phase (status 5, "Left time for preparation") after
    /// AuctionEndRunTimeMinute; no table column holds it. 10 min puts the battle on the hour
    /// (see <see cref="SiegeCountAuctionExtension"/>).
    /// </summary>
    public int SiegeReadyMinutes { get; set; } = 10;

    /// <summary>
    /// How long the sabuk war result (status 9) is held after the castle battle before the site goes idle. Server-side,
    /// unknown officially; players are moved out after GUILD_WAR_SABUK.WarEndAutoOutTimeSec regardless.
    /// </summary>
    public int SabukResultHoldSeconds { get; set; } = 86400;

    /// <summary>
    /// How long the guild tournament's final result is held before the site goes idle. Server-side, unknown officially.
    /// </summary>
    public int TournamentResultHoldSeconds { get; set; } = 86400;

    /// <summary>
    /// Operator-sealed war sites, entries "Kind:siteId" (e.g. "StrongPoint:101", "DarkAltar:201", "Plunder:3010"):
    /// a sealed strong point shows status 1 ("Sealed", the Valley Capture does not start), a dark altar status 2
    /// (sealed), a plunder status 6 (maintenance); no battle opens on a sealed site.
    /// </summary>
    public List<string> GuildWarSealedSites { get; set; } = [];

    /// <summary>
    /// GM content locks the server reports in the game and lobby content lock lists (Game.ContentLocks): entries
    /// "contentsType:contentsValue" (e.g. a CONTENTS type the client then greys out). Empty = nothing locked.
    /// </summary>
    public List<string> ContentLocks { get; set; } = [];

    /// <summary>
    /// Operator overrides of the SYSTEM_DATA combat constants (Game.Combat.CombatConstants), by column name, e.g.
    /// { "Base_Accuracy": 1000, "Per_UserToMonster_MaxAmplify": 10000 }. Empty = the table values (official).
    /// </summary>
    public Dictionary<string, int> CombatConstantOverrides { get; set; } = [];

    /// <summary>
    /// How long a player who attacks an innocent player stays marked as aggressor (pink name, fair game for everyone,
    /// GAME_CLIENT_PK_ASSAULT end time). Server-side; the tables do not carry it.
    /// </summary>
    public int PkAggressorSeconds { get; set; } = 60;

    /// <summary>
    /// Radius (cm) of the safe areas around the safety revival spots of the stages that have safe areas (no PvP inside).
    /// The tables give the spots but not the size of the areas; a spot whose revival scatter (REVIVAL.SafetyWarpRadius) is
    /// wider keeps that width. 0 = no safe areas. See docs/inferred-data.md.
    /// </summary>
    public int SafeAreaRadius { get; set; } = 1500;

    /// <summary>
    /// How long a duel runs before it ends without a winner (GAME_CLIENT_DUEL_START end time). Server-side; the tables
    /// do not carry it. Official: 3 minutes.
    /// </summary>
    public int DuelSeconds { get; set; } = 180;

    /// <summary>
    /// Monster kill EXP in percent of the official amount (100 = official). Applied before the party split, the hunt
    /// EXP stat, the level-gap penalty and boosters.
    /// </summary>
    public int ExpRatePercent { get; set; } = 100;

    /// <summary>
    /// Chance of each monster item drop slot in percent of the table chance (100 = official; a chance never exceeds
    /// certainty).
    /// </summary>
    public int DropRatePercent { get; set; } = 100;

    /// <summary>Amount of currency dropped by monsters in percent of the table amount (100 = official).</summary>
    public int MoneyDropRatePercent { get; set; } = 100;

    /// <summary>
    /// Test and debugging switches (config section Mistgate:Developer), all off by default. See <see cref="DeveloperSettings"/>.
    /// </summary>
    public DeveloperSettings Developer { get; set; } = new();

    /// <summary>
    /// The operator panel and its HTTP API under /admin (config section Mistgate:Admin). See <see cref="AdminSettings"/>.
    /// </summary>
    /// <summary>Optional 32-character hex AES-128 packet cipher key override.</summary>
    public string? PacketKeyHex { get; set; }

    public AdminSettings Admin { get; set; } = new();
}
