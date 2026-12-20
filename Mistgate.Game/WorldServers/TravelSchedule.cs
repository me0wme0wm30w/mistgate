using System.Globalization;
using Mistgate.Config;
using Mistgate.GameData;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// Opening times of the world-travel content, in the content clock (UTC + ServerConfig.ContentClockUtcOffsetHours):
/// <list type="bullet">
/// <item>Expedition: daily from SYSTEM_DATA.Server_Visit_Open_Hour:Server_Visit_Open_Min (21:00) for
/// Server_Visit_Keep_Time seconds (14400 = 4 h); ServerConfig.Developer.ExpeditionAlwaysOpen = the whole day.</item>
/// <item>Domination server: the rounds of ServerConfig.ConquerRounds ("HH:mm-HH:mm"), one all-day round when none are set.</item>
/// </list>
/// </summary>
public static class TravelSchedule
{
    public const int DefaultOpenHour = 21;
    public const int DefaultKeepSeconds = 14400;

    private const long SecondsPerDay = 86400;
    private const long SecondsPerHour = 3600;
    private const int MinutesPerDay = 24 * 60;
    private const string AllDayRound = "00:00-24:00";

    /// <summary>Start of the content-clock day containing <paramref name="now"/> (unix seconds).</summary>
    public static long DayStart(ServerConfig config, long now)
    {
        long offset = config.ContentClockUtcOffsetHours * SecondsPerHour;

        return (now + offset) / SecondsPerDay * SecondsPerDay - offset;
    }

    /// <summary>The expedition window running at <paramref name="now"/>, else the next one.</summary>
    public static TravelWindow Expedition(ServerConfig config, GameTables data, long now)
    {
        var today = DayStart(config, now);
        if (config.Developer.ExpeditionAlwaysOpen)
        {
            return new TravelWindow(today, today + SecondsPerDay);
        }

        var system = data.Table("SYSTEM_DATA").Rows.FirstOrDefault();
        int hour = system?["Server_Visit_Open_Hour"] is { Length: > 0 }
            ? system.Int("Server_Visit_Open_Hour")
            : DefaultOpenHour;
        int minute = system?.Int("Server_Visit_Open_Min") ?? 0;
        int keepSeconds = system?.Int("Server_Visit_Keep_Time") is > 0 and var keep ? keep : DefaultKeepSeconds;
        var openOffset = hour * SecondsPerHour + minute * 60L;

        // Yesterday's window may still run after midnight; otherwise today's or tomorrow's is the next one.
        for (var day = today - SecondsPerDay; day <= today + SecondsPerDay; day += SecondsPerDay)
        {
            var window = new TravelWindow(day + openOffset, day + openOffset + keepSeconds);
            if (now < window.End)
            {
                return window;
            }
        }

        var dayAfter = today + SecondsPerDay;

        return new TravelWindow(dayAfter + openOffset, dayAfter + openOffset + keepSeconds);
    }

    /// <summary>Today's Domination server rounds (content clock).</summary>
    public static List<TravelWindow> ConquerRounds(ServerConfig config, long now)
    {
        var today = DayStart(config, now);
        var rounds = new List<TravelWindow>();

        var specs = config.ConquerRounds.Distinct().ToList();
        if (specs.Count == 0)
        {
            specs.Add(AllDayRound);
        }

        foreach (var spec in specs)
        {
            var parts = spec.Split('-', StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || Minutes(parts[0]) is not { } startMinute || Minutes(parts[1]) is not { } endMinute)
            {
                continue;
            }

            // A round over midnight ends the next day.
            if (endMinute <= startMinute)
            {
                endMinute += MinutesPerDay;
            }

            rounds.Add(new TravelWindow(today + startMinute * 60L, today + endMinute * 60L));
        }

        return rounds
            .OrderBy(w => w.Start)
            .Select((window, index) => window with { Id = index + 1 })
            .ToList();
    }

    /// <summary>The Domination round running at <paramref name="now"/> (null = none).</summary>
    public static TravelWindow? CurrentRound(ServerConfig config, long now)
    {
        var todayAndYesterday = ConquerRounds(config, now).Concat(ConquerRounds(config, now - SecondsPerDay));

        return todayAndYesterday
            .Where(w => w.Contains(now))
            .Select(w => (TravelWindow?)w)
            .FirstOrDefault();
    }

    /// <summary>A well-formed Domination round entry ("HH:mm-HH:mm", the end may be 24:00).</summary>
    public static bool IsRound(string spec)
    {
        var parts = spec.Split('-', StringSplitOptions.TrimEntries);

        return parts.Length == 2 && Minutes(parts[0]) is not null && Minutes(parts[1]) is not null;
    }

    /// <summary>"HH:mm" -> minutes of the day (24:00 allowed); null when malformed.</summary>
    private static int? Minutes(string hhmm)
    {
        var parts = hhmm.Split(':');
        if (parts.Length != 2
            || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var hours)
            || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes))
        {
            return null;
        }

        if (hours is < 0 or > 24 || minutes is < 0 or >= 60)
        {
            return null;
        }

        return hours * 60 + minutes;
    }
}
