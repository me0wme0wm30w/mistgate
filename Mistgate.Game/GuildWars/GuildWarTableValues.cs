using System.Globalization;

namespace Mistgate.Game.GuildWars;

/// <summary>Date and time-of-day values of the war tables, in their several written forms.</summary>
internal static class GuildWarTableValues
{
    public static DateTime WeekStart(DateTime date) =>
        date == DateTime.MinValue ? date : date.Date.AddDays(-(int)date.DayOfWeek);

    /// <summary>"2024-07-07", "2021-10-29 00:00", "2021-5-15 22:00", "(2021,10,24)" -> local date/time (MinValue when empty).</summary>
    public static DateTime Date(string text)
    {
        text = text.Trim();

        if (text.StartsWith('('))
        {
            var parts = ParseNumbers(text, ',');
            if (parts.Length < 3 || parts[0] <= 0)
            {
                return DateTime.MinValue;
            }

            return new DateTime(parts[0], Math.Clamp(parts[1], 1, 12), Math.Clamp(parts[2], 1, 28));
        }

        string[] formats = ["yyyy-M-d H:mm", "yyyy-M-d H:mm:ss", "yyyy-M-d", "yyyy-MM-dd", "yyyy-MM-dd HH:mm"];

        return DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : DateTime.MinValue;
    }

    /// <summary>"22:00", "0:00", "22:00:00", "(0,1)" (hour, minute) -> time of day.</summary>
    public static TimeSpan Time(string text)
    {
        text = text.Trim();

        var separator = text.StartsWith('(') ? ',' : ':';
        var parts = ParseNumbers(text, separator);

        return parts.Length switch
        {
            0 => TimeSpan.Zero,
            1 => TimeSpan.FromHours(parts[0]),
            2 => new TimeSpan(parts[0], parts[1], 0),
            _ => new TimeSpan(parts[0], parts[1], parts[2]),
        };
    }

    /// <summary>The numbers of a separated list, optionally in parentheses (unparsable parts are 0).</summary>
    private static int[] ParseNumbers(string text, char separator) =>
        text.Trim('(', ')')
            .Split(separator)
            .Select(part => int.TryParse(part.Trim(), out var value) ? value : 0)
            .ToArray();
}
