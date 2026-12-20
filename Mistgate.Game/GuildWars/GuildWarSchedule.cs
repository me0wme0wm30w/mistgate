using Mistgate.Config;
using Mistgate.GameData;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// The official war calendars, computed from the client tables in the content clock (UTC + ServerConfig.ContentClockUtcOffsetHours).
/// Week-based cycles are anchored on the tables' start weeks (Sundays: 2024-07-07, 2022-12-04, 2021-10-24...), so day offsets
/// and *DayOfWeek columns count from Sunday = 0; GUILD_WAR_STRONG_POINT.Time_UnProtection_Days_N is N = 1 Monday .. 7 Sunday.
/// <list type="bullet">
/// <item>Tournament: every Contents_StartWeekInterval weeks from Contents_StartWeek: application RequestStartDay RequestStartTime for
/// RequestRunTimeMinute, bracket at MatchOpenDay MatchOpenTime, rounds (GUILD_TOURNAMENT_ROUND) StartDay StartTime +
/// ReadyTimeMinute ready + RunTimeMinute battle.</item>
/// <item>Sabuk: every Contents_StartWeekInterval weeks from Contents_StartWeek: R1/R2/R3 at R*_StartDay R*_StartTime, ready
/// R*_ReadyTimeMinute, battle R*_RunTimeMinute.</item>
/// <item>Siege: every AuctionStartWeekInterval weeks from AuctionOpenStartWeek: auction AuctionStartDayOfWeek AuctionStartTime for
/// AuctionRunTimeMinute, the auction extension (AuctionExtensionTimeMinute, when ServerConfig.SiegeCountAuctionExtension), the attacker
/// is fixed for AuctionEndRunTimeMinute, then ServerConfig.SiegeReadyMinutes ready and the battle (SiegeRunTimeMinute); the result
/// stands until the next cycle's auction opens (client: status 7 shows "Until next auction").</item>
/// <item>Strong points: weekly Time_UnProtection_Days_N StartTime-EndTime from Time_Dynamization; plunder weekly StartDayOfWeek
/// StartTime (ReadyTime_Sec ready + RunTime_Minute); dark altars every Altar_StartWeekInterval weeks from Altar_StartWeek on
/// Altar_BattleStartDayOfWeek Altar_BattleStartTime for Altar_BattleRunTime seconds.</item>
/// </list>
/// The final "Ended" phase of the tournament / sabuk lasts ServerConfig.TournamentResultHoldSeconds / SabukResultHoldSeconds (unknown
/// officially). Strong points, plunder and dark altars have no result status on the wire (they go straight back to protected / idle):
/// their <see cref="ShortEndSeconds"/> "Ended" phase is only the time before players are moved out.
/// </summary>
public sealed class GuildWarSchedule(GameTables data, ServerConfig config)
{
    /// <summary>Player-eviction timer after a battle (GUILD_WAR_SABUK.WarEndAutoOutTimeSec = 300; no other war has a column for it).</summary>
    public const long ShortEndSeconds = 300;

    private const int DaysPerWeek = 7;
    private const int SabukRounds = 3;

    private TimeSpan Offset => TimeSpan.FromHours(config.ContentClockUtcOffsetHours);

    public long Unix(DateTime local) =>
        new DateTimeOffset(DateTime.SpecifyKind(local - Offset, DateTimeKind.Utc)).ToUnixTimeSeconds();

    public DateTime Local(long unix) => DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime + Offset;

    public CsvRow? TournamentRow => data.Table("GUILD_TOURNAMENT_INFO").Rows.FirstOrDefault();

    public CsvRow? SabukRow => data.Table("GUILD_WAR_SABUK").Rows.FirstOrDefault();

    /// <summary>Every scheduled site of every war.</summary>
    public IEnumerable<GuildWarSite> Sites()
    {
        if (TournamentRow is not null)
        {
            yield return new GuildWarSite(GuildWarKind.Tournament, 1);
        }

        if (SabukRow is not null)
        {
            yield return new GuildWarSite(GuildWarKind.Sabuk, 1);
        }

        foreach (var row in data.Table("GUILD_WAR_SIEGE").Rows)
        {
            yield return new GuildWarSite(GuildWarKind.Siege, row.Int("SiegeId"));
        }

        foreach (var row in data.Table("GUILD_WAR_STRONG_POINT").Rows)
        {
            yield return new GuildWarSite(GuildWarKind.StrongPoint, row.Int("StrongPointId"));
        }

        foreach (var row in data.Table("GUILD_WAR_PLUNDER").Rows)
        {
            yield return new GuildWarSite(GuildWarKind.Plunder, row.Int("PlunderId"));
        }

        foreach (var row in data.Table("DARKALTAR").Rows)
        {
            yield return new GuildWarSite(GuildWarKind.DarkAltar, row.Int("Altar_Id"));
        }
    }

    /// <summary>The phase a site is in at <paramref name="now"/> (Idle until the next scheduled phase when none runs).</summary>
    public GuildWarSegment Current(GuildWarSite site, long now)
    {
        var (anchor, period) = Cycle(site);
        if (period <= 0)
        {
            return GuildWarSegment.Idle(site.Kind, site.SiteId, now, long.MaxValue);
        }

        var currentCycle = (long)Math.Floor((Local(now) - anchor).TotalDays / period);
        var nextStart = long.MaxValue;

        for (var cycle = currentCycle - 1; cycle <= currentCycle + 1; cycle++)
        {
            if (cycle < 0)
            {
                continue;
            }

            foreach (var segment in Build(site, anchor.AddDays(cycle * period)))
            {
                if (segment.Contains(now))
                {
                    return segment;
                }

                if (segment.Start > now && segment.Start < nextStart)
                {
                    nextStart = segment.Start;
                }
            }
        }

        return GuildWarSegment.Idle(site.Kind, site.SiteId, now, nextStart) with { NotOpen = now < OpenOf(site) };
    }

    /// <summary>
    /// When a site's content opens (unix seconds, 0 = always): strong point Time_Dynamization (status 0 before), plunder
    /// Contents_OpenDate (status 5 before), dark altar Altar_UnsealTime (sealed before).
    /// </summary>
    public long OpenOf(GuildWarSite site)
    {
        var openText = site.Kind switch
        {
            GuildWarKind.StrongPoint => StrongPoint(site.SiteId)?["Time_Dynamization"],
            GuildWarKind.Plunder => Plunder(site.SiteId)?["Contents_OpenDate"],
            GuildWarKind.DarkAltar => DarkAltar(site.SiteId)?["Altar_UnsealTime"],
            _ => null,
        };

        var openDate = openText is null ? DateTime.MinValue : Date(openText);

        return openDate == DateTime.MinValue ? 0 : Unix(openDate);
    }

    /// <summary>The next (or running) battle start of a site, 0 = none scheduled.</summary>
    public long NextBattle(GuildWarSite site, long now)
    {
        var (anchor, period) = Cycle(site);
        if (period <= 0)
        {
            return 0;
        }

        var currentCycle = Math.Max(0, (long)Math.Floor((Local(now) - anchor).TotalDays / period));

        for (var cycle = currentCycle; cycle <= currentCycle + 1; cycle++)
        {
            foreach (var segment in Build(site, anchor.AddDays(cycle * period)))
            {
                if (segment.Phase == GuildWarPhase.Battle && segment.End > now)
                {
                    return segment.Start;
                }
            }
        }

        return 0;
    }

    /// <summary>First day (local midnight) and length in days of a site's cycle.</summary>
    private (DateTime Anchor, int PeriodDays) Cycle(GuildWarSite site) => site.Kind switch
    {
        GuildWarKind.Tournament when TournamentRow is { } tournament =>
            (Date(tournament["Contents_StartWeek"]), Weeks(tournament.Int("Contents_StartWeekInterval"))),
        GuildWarKind.Sabuk when SabukRow is { } sabuk =>
            (Date(sabuk["Contents_StartWeek"]), Weeks(sabuk.Int("Contents_StartWeekInterval"))),
        GuildWarKind.Siege when Siege(site.SiteId) is { } siege =>
            (Date(siege["AuctionOpenStartWeek"]), Weeks(siege.Int("AuctionStartWeekInterval"))),
        GuildWarKind.StrongPoint when StrongPoint(site.SiteId) is { } strongPoint =>
            (WeekStart(Date(strongPoint["Time_Dynamization"])), DaysPerWeek),
        GuildWarKind.Plunder when Plunder(site.SiteId) is { } plunder =>
            (WeekStart(Date(plunder["Contents_OpenDate"])), DaysPerWeek),
        GuildWarKind.DarkAltar when DarkAltar(site.SiteId) is { } altar =>
            (WeekStart(Date(altar["Altar_StartWeek"])), Weeks(altar.Int("Altar_StartWeekInterval"))),
        _ => (DateTime.MinValue, 0),
    };

    /// <summary>A week interval from a table in days (at least one week).</summary>
    private static int Weeks(int interval) => DaysPerWeek * Math.Max(1, interval);

    public CsvRow? Siege(int id) => data.Table("GUILD_WAR_SIEGE").Find("SiegeId", id);

    public CsvRow? StrongPoint(int id) => data.Table("GUILD_WAR_STRONG_POINT").Find("StrongPointId", id);

    public CsvRow? Plunder(int id) => data.Table("GUILD_WAR_PLUNDER").Find("PlunderId", id);

    public CsvRow? DarkAltar(int id) => data.Table("DARKALTAR").Find("Altar_Id", id);

    public IReadOnlyList<CsvRow> TournamentRounds =>
        data.Table("GUILD_TOURNAMENT_ROUND").Rows.OrderBy(r => r.Int("RoundId")).ToList();

    /// <summary>The phases of one cycle starting at <paramref name="cycleStart"/> (local midnight).</summary>
    public List<GuildWarSegment> Build(GuildWarSite site, DateTime cycleStart)
    {
        var segments = new List<GuildWarSegment>();

        switch (site.Kind)
        {
            case GuildWarKind.Tournament when TournamentRow is { } tournament:
                BuildTournament(segments, site, cycleStart, tournament);
                break;
            case GuildWarKind.Sabuk when SabukRow is { } sabuk:
                BuildSabuk(segments, site, cycleStart, sabuk);
                break;
            case GuildWarKind.Siege when Siege(site.SiteId) is { } siege:
                BuildSiege(segments, site, cycleStart, siege);
                break;
            case GuildWarKind.StrongPoint when StrongPoint(site.SiteId) is { } strongPoint:
                BuildStrongPoint(segments, site, cycleStart, strongPoint);
                break;
            case GuildWarKind.Plunder when Plunder(site.SiteId) is { } plunder:
                BuildPlunder(segments, site, cycleStart, plunder);
                break;
            case GuildWarKind.DarkAltar when DarkAltar(site.SiteId) is { } altar:
                BuildDarkAltar(segments, site, cycleStart, altar);
                break;
        }

        return segments;
    }

    /// <summary>Append one phase (skipped when empty) of the cycle starting at <paramref name="cycleStart"/>.</summary>
    private void Add(
        List<GuildWarSegment> segments,
        GuildWarSite site,
        DateTime cycleStart,
        int round,
        GuildWarPhase phase,
        DateTime start,
        DateTime end,
        DateTime battleStart,
        DateTime battleEnd)
    {
        if (end <= start)
        {
            return;
        }

        segments.Add(new GuildWarSegment(site.Kind, site.SiteId, round, phase,
            Unix(start), Unix(end), Unix(cycleStart), Unix(battleStart), Unix(battleEnd)));
    }

    /// <summary>Ready (from <paramref name="ready"/>), Battle and Ended (until <paramref name="next"/>) of one round.</summary>
    private void AddRound(
        List<GuildWarSegment> segments,
        GuildWarSite site,
        DateTime cycleStart,
        int round,
        DateTime ready,
        DateTime battle,
        DateTime end,
        DateTime next)
    {
        Add(segments, site, cycleStart, round, GuildWarPhase.Ready, ready, battle, battle, end);
        Add(segments, site, cycleStart, round, GuildWarPhase.Battle, battle, end, battle, end);
        Add(segments, site, cycleStart, round, GuildWarPhase.Ended, end, next, battle, end);
    }

    private void BuildTournament(List<GuildWarSegment> segments, GuildWarSite site, DateTime cycleStart, CsvRow tournament)
    {
        var applicationStart = cycleStart.AddDays(tournament.Int("RequestStartDay")) + Time(tournament["RequestStartTime"]);
        if (applicationStart < Date(tournament["Contents_OpenDate"]))
        {
            return;
        }

        var applicationEnd = applicationStart.AddMinutes(tournament.Int("RequestRunTimeMinute"));
        var matchOpen = cycleStart.AddDays(tournament.Int("MatchOpenDay")) + Time(tournament["MatchOpenTime"]);
        var rounds = TournamentRounds;

        DateTime ReadyOf(int index) => cycleStart.AddDays(rounds[index].Int("StartDay")) + Time(rounds[index]["StartTime"]);

        var firstReady = rounds.Count > 0 ? ReadyOf(0) : matchOpen;
        Add(segments, site, cycleStart, 0, GuildWarPhase.Application,
            applicationStart, applicationEnd, applicationStart, applicationEnd);
        Add(segments, site, cycleStart, 0, GuildWarPhase.Closed, applicationEnd, matchOpen, applicationEnd, matchOpen);
        Add(segments, site, cycleStart, 0, GuildWarPhase.Matched, matchOpen, firstReady, matchOpen, matchOpen);

        for (var i = 0; i < rounds.Count; i++)
        {
            var ready = ReadyOf(i);
            var battle = ready.AddMinutes(rounds[i].Int("ReadyTimeMinute"));
            var end = battle.AddMinutes(rounds[i].Int("RunTimeMinute"));
            var next = i + 1 < rounds.Count ? ReadyOf(i + 1) : end.AddSeconds(config.TournamentResultHoldSeconds);

            AddRound(segments, site, cycleStart, rounds[i].Int("RoundId"), ready, battle, end, next);
        }
    }

    private void BuildSabuk(List<GuildWarSegment> segments, GuildWarSite site, DateTime cycleStart, CsvRow sabuk)
    {
        if (cycleStart.AddDays(sabuk.Int("R1_StartDay")) < Date(sabuk["Contents_OpenDate"]).Date)
        {
            return;
        }

        DateTime ReadyOf(int round) =>
            cycleStart.AddDays(sabuk.Int($"R{round}_StartDay")) + Time(sabuk[$"R{round}_StartTime"]);

        for (var round = 1; round <= SabukRounds; round++)
        {
            var ready = ReadyOf(round);
            var battle = ready.AddMinutes(sabuk.Int($"R{round}_ReadyTimeMinute"));
            var end = battle.AddMinutes(sabuk.Int($"R{round}_RunTimeMinute"));
            var next = round < SabukRounds ? ReadyOf(round + 1) : end.AddSeconds(config.SabukResultHoldSeconds);

            AddRound(segments, site, cycleStart, round, ready, battle, end, next);
        }
    }

    private void BuildSiege(List<GuildWarSegment> segments, GuildWarSite site, DateTime cycleStart, CsvRow siege)
    {
        DateTime AuctionStart(DateTime cycle) =>
            cycle.AddDays(siege.Int("AuctionStartDayOfWeek")) + Time(siege["AuctionStartTime"]);

        var auctionStart = AuctionStart(cycleStart);
        if (auctionStart < Date(siege["SiegeOpenDate"]))
        {
            return;
        }

        var extensionMinutes = config.SiegeCountAuctionExtension ? siege.Int("AuctionExtensionTimeMinute") : 0;
        var auctionEnd = auctionStart.AddMinutes(siege.Int("AuctionRunTimeMinute"));
        var extensionEnd = auctionEnd.AddMinutes(extensionMinutes);
        var ready = extensionEnd.AddMinutes(siege.Int("AuctionEndRunTimeMinute"));
        var battle = ready.AddMinutes(Math.Max(0, config.SiegeReadyMinutes));
        var end = battle.AddMinutes(siege.Int("SiegeRunTimeMinute"));
        var nextAuction = AuctionStart(cycleStart.AddDays(Weeks(siege.Int("AuctionStartWeekInterval"))));

        Add(segments, site, cycleStart, 0, GuildWarPhase.Application, auctionStart, auctionEnd, battle, end);
        Add(segments, site, cycleStart, 0, GuildWarPhase.AuctionExtension, auctionEnd, extensionEnd, battle, end);
        Add(segments, site, cycleStart, 0, GuildWarPhase.Matched, extensionEnd, ready, battle, end);
        AddRound(segments, site, cycleStart, 1, ready, battle, end, nextAuction);
    }

    private void BuildStrongPoint(List<GuildWarSegment> segments, GuildWarSite site, DateTime cycleStart, CsvRow strongPoint)
    {
        var openDate = Date(strongPoint["Time_Dynamization"]);

        // Day N = 1 Monday .. 7 Sunday; the cycle starts on a Sunday.
        for (var dayNumber = 1; dayNumber <= DaysPerWeek; dayNumber++)
        {
            var from = Time(strongPoint[$"Time_UnProtection_Days_{dayNumber}StartTime"]);
            var to = Time(strongPoint[$"Time_UnProtection_Days_{dayNumber}EndTime"]);
            if (from == TimeSpan.Zero && to == TimeSpan.Zero)
            {
                continue;
            }

            var day = cycleStart.AddDays(dayNumber % DaysPerWeek);
            var start = day + from;
            var end = to > from ? day + to : day.AddDays(1) + to;

            if (start >= openDate)
            {
                AddRound(segments, site, cycleStart, 1, start, start, end, end.AddSeconds(ShortEndSeconds));
            }
        }
    }

    private void BuildPlunder(List<GuildWarSegment> segments, GuildWarSite site, DateTime cycleStart, CsvRow plunder)
    {
        var ready = cycleStart.AddDays(plunder.Int("StartDayOfWeek")) + Time(plunder["StartTime"]);
        if (ready < Date(plunder["Contents_OpenDate"]))
        {
            return;
        }

        var battle = ready.AddSeconds(plunder.Int("ReadyTime_Sec"));
        var end = battle.AddMinutes(plunder.Int("RunTime_Minute"));

        AddRound(segments, site, cycleStart, 1, ready, battle, end, end.AddSeconds(ShortEndSeconds));
    }

    private void BuildDarkAltar(List<GuildWarSegment> segments, GuildWarSite site, DateTime cycleStart, CsvRow altar)
    {
        var battle = cycleStart.AddDays(altar.Int("Altar_BattleStartDayOfWeek")) + Time(altar["Altar_BattleStartTime"]);
        var end = battle.AddSeconds(altar.Int("Altar_BattleRunTime"));

        AddRound(segments, site, cycleStart, 1, battle, battle, end, end.AddSeconds(ShortEndSeconds));
    }

    // ---------------------------------------------------------------- table value parsing

    private static DateTime WeekStart(DateTime date) => GuildWarTableValues.WeekStart(date);

    /// <summary>"2024-07-07", "2021-10-29 00:00", "2021-5-15 22:00", "(2021,10,24)" -> local date/time (MinValue when empty).</summary>
    public static DateTime Date(string text) => GuildWarTableValues.Date(text);

    /// <summary>"22:00", "0:00", "22:00:00", "(0,1)" (hour, minute) -> time of day.</summary>
    public static TimeSpan Time(string text) => GuildWarTableValues.Time(text);
}
