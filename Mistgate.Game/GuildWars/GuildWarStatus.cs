namespace Mistgate.Game.GuildWars;

/// <summary>
/// Wire status values (_guild_tournament_info.guild_tournament_status, _sabuk_info.sabuk_status, _siege_info.siege_status,
/// _strong_point_info_v2.strong_point_status, _plunder_info.plunder_status, _dark_altar_info.dark_altar_status).
/// How the client reads them:
/// <list type="bullet">
/// <item>tournament: statuses 5, 8, 11, 14, 17 are "round over" (the client shows the round result) -> 3 states per round,
/// round r = Ready 3r, Battle 3r+1, End 3r+2; 1 = application, 2 = application closed / bracket.</item>
/// <item>sabuk: statuses 3, 6, 9 (and 10) are "round over" (result shown) -> round r = Ready 3r-2, Battle 3r-1, End 3r.</item>
/// <item>siege: 1 auction, 2 auction extension, 3 attacker decided (announcement), 4 cancelled with no bids (timer to the
/// next auction), 5 ready (preparation timer, enter button shown), 6 battle (START_SIEGE_BATTLE implies 6), 7 ended
/// (RESULT_SIEGE_TO_ALL_USER implies 7; timer to the next auction). 8 has no display: never sent.</item>
/// <item>strong point (attack check, UI map): 0 inactive (before Time_Dynamization), 1 sealed, 2 protected,
/// 3 battle - the Monolith can only be attacked at 3.</item>
/// <item>plunder (enter checks, HUD): 0 idle (also right after a battle), 1 ready, 2 battle,
/// 3 ended because the King clan changed, 4 protected (ProtectionDay), 5 not open yet (Contents_OpenDate), 6 maintenance.</item>
/// <item>dark altar (store, attack check, map): 0 protected (idle and after the battle; "Summoning"
/// when altar_gen_time &gt; 0), 1 battle, 2/3 sealed (3 is not used here).</item>
/// </list>
/// </summary>
public static class GuildWarStatus
{
    public const int SiegeAuction = 1;
    public const int SiegeAuctionExtension = 2;
    public const int SiegeAttackerDecided = 3;
    public const int SiegeCancelled = 4;
    public const int SiegeReady = 5;
    public const int SiegeBattle = 6;
    public const int SiegeEnded = 7;

    public const int StrongPointInactive = 0;
    public const int StrongPointSealed = 1;
    public const int StrongPointProtected = 2;
    public const int StrongPointBattle = 3;

    public const int PlunderIdle = 0;
    public const int PlunderReady = 1;
    public const int PlunderBattle = 2;
    public const int PlunderKingChanged = 3;
    public const int PlunderProtected = 4;
    public const int PlunderNotOpen = 5;
    public const int PlunderMaintenance = 6;

    public const int DarkAltarProtected = 0;
    public const int DarkAltarBattle = 1;
    public const int DarkAltarSealed = 2;

    /// <summary>Tournament and sabuk rounds take three wire statuses each (ready, battle, end).</summary>
    private const int StatusesPerRound = 3;

    private const int TournamentApplication = 1;
    private const int TournamentBracket = 2;

    public static int Of(GuildWarSegment segment) => segment.Kind switch
    {
        GuildWarKind.Tournament => Tournament(segment),
        GuildWarKind.Sabuk => Sabuk(segment),
        GuildWarKind.Siege => Siege(segment),
        GuildWarKind.StrongPoint => StrongPoint(segment),
        GuildWarKind.Plunder => Plunder(segment),
        GuildWarKind.DarkAltar => DarkAltar(segment),
        _ => 0,
    };

    /// <summary>Round r: ready 3r, battle 3r+1, end 3r+2.</summary>
    private static int Tournament(GuildWarSegment segment) => segment.Phase switch
    {
        GuildWarPhase.Application => TournamentApplication,
        GuildWarPhase.Closed or GuildWarPhase.Matched => TournamentBracket,
        GuildWarPhase.Ready => StatusesPerRound * segment.Round,
        GuildWarPhase.Battle => StatusesPerRound * segment.Round + 1,
        GuildWarPhase.Ended => StatusesPerRound * segment.Round + 2,
        _ => 0,
    };

    /// <summary>Round r: ready 3r-2, battle 3r-1, end 3r.</summary>
    private static int Sabuk(GuildWarSegment segment) => segment.Phase switch
    {
        GuildWarPhase.Ready => StatusesPerRound * segment.Round - 2,
        GuildWarPhase.Battle => StatusesPerRound * segment.Round - 1,
        GuildWarPhase.Ended => StatusesPerRound * segment.Round,
        _ => 0,
    };

    private static int Siege(GuildWarSegment segment) => segment.Phase switch
    {
        GuildWarPhase.Application => SiegeAuction,
        GuildWarPhase.AuctionExtension => SiegeAuctionExtension,
        GuildWarPhase.Idle => 0,

        // No attacker: "Until next auction".
        _ when segment.Cancelled => SiegeCancelled,
        GuildWarPhase.Closed or GuildWarPhase.Matched => SiegeAttackerDecided,
        GuildWarPhase.Ready => SiegeReady,
        GuildWarPhase.Battle => SiegeBattle,

        // Held until the next auction opens (GuildWarSchedule).
        GuildWarPhase.Ended => SiegeEnded,
        _ => 0,
    };

    private static int StrongPoint(GuildWarSegment segment)
    {
        if (segment.Sealed)
        {
            return StrongPointSealed;
        }

        if (IsOpen(segment))
        {
            return StrongPointBattle;
        }

        return segment.NotOpen ? StrongPointInactive : StrongPointProtected;
    }

    private static int Plunder(GuildWarSegment segment)
    {
        if (segment.Sealed)
        {
            return PlunderMaintenance;
        }

        if (segment.NotOpen)
        {
            return PlunderNotOpen;
        }

        return segment.Phase switch
        {
            GuildWarPhase.Ready or GuildWarPhase.Battle or GuildWarPhase.Ended when segment.Cancelled =>
                PlunderKingChanged,
            GuildWarPhase.Ready => PlunderReady,
            GuildWarPhase.Battle => PlunderBattle,

            // Ended = players being moved out: no result status on the wire.
            _ => PlunderIdle,
        };
    }

    private static int DarkAltar(GuildWarSegment segment)
    {
        if (segment.Sealed || segment.NotOpen)
        {
            return DarkAltarSealed;
        }

        return IsOpen(segment) ? DarkAltarBattle : DarkAltarProtected;
    }

    /// <summary>True while the battlefield can be entered (ready or battle).</summary>
    public static bool IsOpen(GuildWarSegment segment) => segment.Phase is GuildWarPhase.Ready or GuildWarPhase.Battle;

    /// <summary>Siege bids are taken (auction or its extension).</summary>
    public static bool IsBidding(GuildWarPhase phase) =>
        phase is GuildWarPhase.Application or GuildWarPhase.AuctionExtension;
}
