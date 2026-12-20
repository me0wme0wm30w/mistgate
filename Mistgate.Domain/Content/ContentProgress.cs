namespace Mistgate.Domain.Content;

/// <summary>
/// Generic per-character progress row for content systems (shop purchase limits, passes, events, dungeons,
/// trainings...).
/// Keyed by (CharacterId, Kind, Key); see <see cref="ContentKinds"/> for the kinds and what Value/Value2/Time/Data
/// mean.
/// </summary>
public sealed class ContentProgress
{
    public long CharacterId { get; set; }

    /// <summary>Content system (ContentKinds.*).</summary>
    public string Kind { get; set; } = "";

    /// <summary>Table id within the system (goods id, pass id, dungeon ticket type...).</summary>
    public long Key { get; set; }

    /// <summary>Primary counter (buy count, level, step, ticket count...).</summary>
    public long Value { get; set; }

    /// <summary>Secondary counter (bitmask, grade, buy count...).</summary>
    public long Value2 { get; set; }

    /// <summary>Unix seconds: last counted / timer expiry, depending on the kind.</summary>
    public long Time { get; set; }

    /// <summary>Free-form payload (comma separated ints, e.g. bingo card or option rolls).</summary>
    public string Data { get; set; } = "";

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
