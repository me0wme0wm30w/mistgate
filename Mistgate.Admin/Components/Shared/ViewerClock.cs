using System.Globalization;

namespace Mistgate.Admin.Components.Shared;

/// <summary>
/// The time zone of the admin looking at the panel (one per browser session): times stored in UTC are shown in it, and
/// times typed into forms are read in it. Until the browser has told its zone, everything stays UTC.
/// </summary>
public sealed class ViewerClock
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public TimeZoneInfo Zone { get; private set; } = TimeZoneInfo.Utc;

    /// <summary>The zone's name as the browser gave it ("Europe/Berlin"), or "UTC".</summary>
    public string Label { get; private set; } = "UTC";

    /// <summary>Adopts the browser's IANA zone; an unknown or empty name keeps UTC. True when the zone changed.</summary>
    public bool Use(string? zoneName)
    {
        if (string.IsNullOrWhiteSpace(zoneName) || !TimeZoneInfo.TryFindSystemTimeZoneById(zoneName, out var zone))
        {
            return false;
        }

        if (zone.Id == Zone.Id)
        {
            return false;
        }

        Zone = zone;
        Label = zoneName;

        return true;
    }

    public string Format(DateTime? utc) =>
        utc is { } value ? ToLocal(value).ToString("yyyy-MM-dd HH:mm", Culture) : Display.None;

    public string FormatSeconds(DateTime? utc) =>
        utc is { } value ? ToLocal(value).ToString("yyyy-MM-dd HH:mm:ss", Culture) : Display.None;

    /// <summary>A stored UTC time in the viewer's zone (for display and as a form's starting value).</summary>
    public DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    /// <summary>A time typed by the viewer, in their zone, as UTC.</summary>
    public DateTime ToUtc(DateTime typed) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(typed, DateTimeKind.Unspecified), Zone);
}
