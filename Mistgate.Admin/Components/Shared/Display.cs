using System.Globalization;
using System.Text.Json;

namespace Mistgate.Admin.Components.Shared;

/// <summary>How the panel writes durations, sizes and values (times: <see cref="ViewerClock"/>).</summary>
public static class Display
{
    public const string None = "—";

    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>"in 3h 12m" / "5m ago" relative to now.</summary>
    public static string Relative(DateTime? time)
    {
        if (time is not { } value)
        {
            return "";
        }

        var delta = value - DateTime.UtcNow;
        var span = Duration((long)Math.Abs(delta.TotalSeconds));

        return delta.TotalSeconds >= 0 ? $"in {span}" : $"{span} ago";
    }

    /// <summary>"2d 4h", "3h 12m", "45s".</summary>
    public static string Duration(long seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Max(0, seconds));

        if (span.TotalDays >= 1)
        {
            return $"{(int)span.TotalDays}d {span.Hours}h";
        }

        if (span.TotalHours >= 1)
        {
            return $"{span.Hours}h {span.Minutes}m";
        }

        return span.TotalMinutes >= 1 ? $"{span.Minutes}m {span.Seconds}s" : $"{span.Seconds}s";
    }

    public static string Bytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;

        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return value.ToString(unit == 0 ? "0" : "0.0", Culture) + " " + units[unit];
    }

    public static string Number(long value) => value.ToString("N0", Culture);

    /// <summary>A setting value for reading: text without quotes, lists and maps as compact JSON, empty as "(empty)".</summary>
    public static string Value(JsonElement? value)
    {
        if (value is not { } element)
        {
            return None;
        }

        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() is { Length: > 0 } text ? text : "(empty)",
            JsonValueKind.True => "on",
            JsonValueKind.False => "off",
            JsonValueKind.Array when element.GetArrayLength() == 0 => "(empty)",
            JsonValueKind.Object when !element.EnumerateObject().Any() => "(empty)",
            JsonValueKind.Null or JsonValueKind.Undefined => None,
            _ => element.GetRawText(),
        };
    }

    /// <summary>A stored audit value (JSON or plain text) for reading.</summary>
    public static string AuditValue(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return None;
        }

        try
        {
            using var document = JsonDocument.Parse(raw);
            return Value(document.RootElement.Clone());
        }
        catch (JsonException)
        {
            return raw;
        }
    }

    /// <summary>A service message as a sentence: capital first letter.</summary>
    public static string Sentence(string text) =>
        text.Length == 0 ? text : char.ToUpper(text[0], Culture) + text[1..];
}
