namespace Mistgate.Game;

/// <summary>Unix timestamps for DB DateTimes (SQLite hands them back as Unspecified; they are stored as UTC).</summary>
public static class UnixTime
{
    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static long Seconds(DateTime time)
    {
        var utcTime = DateTime.SpecifyKind(time, DateTimeKind.Utc);

        return new DateTimeOffset(utcTime).ToUnixTimeSeconds();
    }

    public static long Seconds(DateTime? time) => time is { } value ? Seconds(value) : 0;

    public static DateTime FromSeconds(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
}
