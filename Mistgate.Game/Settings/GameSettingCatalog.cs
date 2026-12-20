using Mistgate.Config;

namespace Mistgate.Game.Settings;

/// <summary>
/// Every ServerConfig value the operator tunes at run time from the admin panel, with what the panel needs to edit it.
/// Infrastructure values (ports, database, cluster, paths, secrets) are not here: they stay in appsettings / the
/// environment and need a restart. See docs/settings.md for the full inventory.
/// </summary>
public static class GameSettingCatalog
{
    public const string Rates = "Rates";
    public const string Progression = "Progression";
    public const string Clock = "Daily reset and clock";
    public const string Combat = "Combat and PvP";
    public const string Bosses = "Bosses";
    public const string DeadValley = "Dead Valley";
    public const string GuildWars = "Guild wars";
    public const string Travel = "World travel";
    public const string Access = "Access and maintenance";
    public const string Developer = "Developer";

    private const int Day = 86400;
    private const string ServerSide = "server-side in the official game; best-known value kept";

    public static IReadOnlyList<GameSettingDefinition> All { get; } =
    [
        Integer(nameof(ServerConfig.ExpRatePercent), Rates, "EXP rate", "Monster kill EXP in percent of the official "
            + "amount, before party split, hunt EXP stats, level-gap penalty and boosters.", 0, 100_000, "%"),
        Integer(nameof(ServerConfig.DropRatePercent), Rates, "Item drop rate", "Chance of each monster item drop slot "
            + "in percent of the table chance.", 0, 100_000, "%"),
        Integer(nameof(ServerConfig.MoneyDropRatePercent), Rates, "Currency drop rate", "Amount of currency monsters "
            + "drop in percent of the table amount.", 0, 100_000, "%"),

        Integer(nameof(ServerConfig.LevelCap), Progression, "Level cap", "Highest character level of the server, raised "
            + "over time by the operator. 0 = the class maximum of the game tables.", 0, 1000, "level")
            with { Official = "the official cap is raised by the operator over time; 0 = the table maximum" },
        Flag(nameof(ServerConfig.MailOnFullBag), Progression, "Mail rewards on a full bag", "Rewards that do not fit "
            + "in a full bag are sent by mail instead of growing the bag past its size."),

        Integer(nameof(ServerConfig.DailyResetHourUtc), Clock, "Daily reset hour (UTC)", "Hour of the daily content "
            + "reset; the weekly reset happens at the same hour on the table's settlement weekday.", 0, 23, "hour")
            with { Apply = SettingApply.Restart, Official = "official servers reset at their region's local time" },
        Integer(nameof(ServerConfig.ContentClockUtcOffsetHours), Clock, "Content clock UTC offset", "UTC offset of the "
            + "clock the schedules (bosses, guild wars, expedition, Domination) are written in.", -12, 14, "hours")
            with { Apply = SettingApply.Restart, Official = "official servers use their region's local time" },
        Choice(nameof(ServerConfig.BuffAlignRounding), Clock, "Day-aligned buff end", "Mission Tag buffs end at the "
            + "daily reset before (Before) or after (After) their nominal end.", Enum.GetNames<BuffAlignRounding>())
            with { Official = ServerSide },

        Integer(nameof(ServerConfig.PartyShareRange), Combat, "Party share range", "Distance within which party "
            + "members share a kill's EXP and loot. 0 = in view.", 0, 100_000, "cm")
            with { Kind = SettingKind.Number, Official = ServerSide },
        Integer(nameof(ServerConfig.PkAggressorSeconds), Combat, "Aggressor duration", "How long a player who attacks "
            + "an innocent player stays marked as aggressor.", 1, Day, "seconds") with { Official = ServerSide },
        Integer(nameof(ServerConfig.SafeAreaRadius), Combat, "Safe area radius", "Radius of the safe areas around the "
            + "safety revival spots of stages with safe areas; 0 = none.", 0, 100000, "cm") with { Official = ServerSide },
        Integer(nameof(ServerConfig.DuelSeconds), Combat, "Duel time limit", "How long a duel lasts before it ends "
            + "without a winner.", 10, 3600, "seconds") with { Official = "official = 180 (3 minutes)" },
        Map(nameof(ServerConfig.CombatConstantOverrides), Combat, "Combat constant overrides", "Combat constants by "
            + "SYSTEM_DATA column name. Empty = the table values.", GameSettingRules.ColumnNames),

        Integer(nameof(ServerConfig.BossDropRanks), Bosses, "World boss reward ranks", "How many top contribution "
            + "ranks (a party counts once) each receive a roll of the boss drop.", 0, 1000, "ranks")
            with { Official = ServerSide },
        Integer(nameof(ServerConfig.BossContributionListSize), Bosses, "Contribution list size", "How many "
            + "contribution ranks the boss ranking lists.", 1, 1000, "ranks") with { Official = ServerSide },
        Integer(nameof(ServerConfig.BossResultMinutes), Bosses, "Boss result display", "Minutes the final ranking of a "
            + "killed boss stays viewable in its zone.", 0, 1440, "minutes") with { Official = ServerSide },
        Integer(nameof(ServerConfig.GuildCoopBossMinutes), Bosses, "Clan boss stay", "Minutes a summoned clan boss "
            + "stays before it leaves when it is not killed.", 1, 1440, "minutes") with { Official = ServerSide },

        Map(nameof(ServerConfig.DeadValleyStoneMix), DeadValley, "Cintamani Stone mix", "Which Cintamani Stone stands "
            + "on a stone spot, by MONSTER id and relative weight.", GameSettingRules.MonsterIds)
            with { Official = ServerSide },
        Integer(nameof(ServerConfig.DeadValleyStoneRespawnSeconds), DeadValley, "Cintamani Stone respawn", "Seconds "
            + "after a stone is destroyed until a new one stands on its spot.", 1, 3600, "seconds")
            with { Official = ServerSide },

        .. GuildWarSettings(),

        TextList(nameof(ServerConfig.ConquerRounds), Travel, "Domination rounds", "Domination server opening rounds, "
            + "\"HH:mm-HH:mm\" in the content clock. Empty = open all day.", GameSettingRules.ConquerRounds)
            with { Official = ServerSide },
        Flag(nameof(ServerConfig.ExpeditionAnyWorldOfRegion), Travel, "Expedition to any world of the region",
            "Expeditions may target every other open world of the same region.") with { Official = ServerSide },

        Flag(nameof(ServerConfig.GuestLoginAllowed), Access, "Guest login", "Offer the client's guest login."),
        TextList(nameof(ServerConfig.ContentLocks), Access, "Content locks", "Contents greyed out in the client, "
            + "\"contentsType:contentsValue\" entries. Players see a change at their next login.",
            GameSettingRules.ContentLocks),
        Text("RuntimeState.DrainNotice", Access, "Maintenance notice", "Notice shown to everyone online when a "
            + "graceful stop begins. Empty = no notice."),

        .. DeveloperSettings(),
    ];

    /// <summary>Declared after <see cref="All"/>, so the list exists when the index is built.</summary>
    private static readonly IReadOnlyDictionary<string, GameSettingDefinition> ByKey =
        All.ToDictionary(definition => definition.Key, StringComparer.OrdinalIgnoreCase);

    public static GameSettingDefinition? Find(string key) => ByKey.GetValueOrDefault(key);

    private static IEnumerable<GameSettingDefinition> GuildWarSettings() =>
    [
        Integer(nameof(ServerConfig.GuildTournamentMinGuilds), GuildWars, "Tournament minimum clans", "Clans needed "
            + "for a tournament / sabuk cycle to run. 0 = the table minimum.", 0, 1000, "clans"),
        TextList(nameof(ServerConfig.GuildWarSealedSites), GuildWars, "Sealed war sites", "Strong points, dark altars "
            + "and plunders that do not take place, \"Kind:siteId\" entries.", GameSettingRules.SealedSites),
        Text(nameof(ServerConfig.SiegeCaptureLocation), GuildWars, "Siege capture point", "Where the siege capture "
            + "point stands on the siege stage, used from the next siege battle.", GameSettingRules.Location)
            with { Official = ServerSide },
        Flag(nameof(ServerConfig.SiegeCountAuctionExtension), GuildWars, "Siege auction extension", "Count the "
            + "auction extension window before the siege ready phase (battle Sunday 22:00).")
            with { Apply = SettingApply.Restart, Official = ServerSide },
        Integer(nameof(ServerConfig.SiegeReadyMinutes), GuildWars, "Siege ready phase", "Length of the siege ready "
            + "phase.", 0, 1440, "minutes") with { Apply = SettingApply.Restart, Official = ServerSide },
        Integer(nameof(ServerConfig.SabukResultHoldSeconds), GuildWars, "Sabuk result hold", "How long the sabuk war "
            + "result is shown before the site goes idle.", 0, 7 * Day, "seconds")
            with { Apply = SettingApply.Restart, Official = ServerSide },
        Integer(nameof(ServerConfig.TournamentResultHoldSeconds), GuildWars, "Tournament result hold", "How long the "
            + "tournament final result is shown before the site goes idle.", 0, 7 * Day, "seconds")
            with { Apply = SettingApply.Restart, Official = ServerSide },
    ];

    private static IEnumerable<GameSettingDefinition> DeveloperSettings() =>
    [
        Flag("Developer.GamemasterCommands", Developer, "GM chat commands", "Accept GM slash commands in chat "
            + "(/money, /mail, /level, /war ...). Test instances only.") with { Tier = SettingTier.Developer },
        Flag("Developer.ExpeditionAlwaysOpen", Developer, "Expedition always open", "Open the expedition all day "
            + "instead of its table window.") with { Tier = SettingTier.Developer },
        TextList("Developer.GuildWarForceStart", Developer, "Forced guild wars at start", "Guild war runs opened when "
            + "the war clock starts.", GameSettingRules.ForceStarts)
            with { Tier = SettingTier.Developer, Apply = SettingApply.Restart },
        Flag("Developer.MonsterDamageFloor", Developer, "Monster damage floor", "Not official: monsters die in a few "
            + "hits whatever the gear.") with { Tier = SettingTier.Developer },
        Flag("Developer.UnverifiedFrontLogins", Developer, "Unverified Front logins", "Accept SDK and test logins "
            + "without a server-issued key: anyone can log in as anyone. Test instances only.")
            with { Tier = SettingTier.Developer },
        Flag("Developer.DebugRoutes", Developer, "Debug HTTP routes", "Map the /debug/* HTTP routes (navmesh probe), "
            + "open to anyone who reaches the HTTP port. Test instances only.")
            with { Tier = SettingTier.Developer, Apply = SettingApply.Restart },
    ];

    private static GameSettingDefinition Integer(
        string key, string group, string label, string description, double min, double max, string unit) =>
        new(key, group, label, description, SettingKind.Integer) { Min = min, Max = max, Unit = unit };

    private static GameSettingDefinition Flag(string key, string group, string label, string description) =>
        new(key, group, label, description, SettingKind.Boolean);

    private static GameSettingDefinition Text(
        string key, string group, string label, string description, Func<object, string?>? rule = null) =>
        new(key, group, label, description, SettingKind.Text) { Rule = rule };

    private static GameSettingDefinition Choice(
        string key, string group, string label, string description, IReadOnlyList<string> values) =>
        new(key, group, label, description, SettingKind.Choice) { AllowedValues = values };

    private static GameSettingDefinition TextList(
        string key, string group, string label, string description, Func<object, string?> rule) =>
        new(key, group, label, description, SettingKind.TextList) { Rule = rule };

    private static GameSettingDefinition Map(
        string key, string group, string label, string description, Func<object, string?> rule) =>
        new(key, group, label, description, SettingKind.IntegerMap) { Rule = rule };
}
