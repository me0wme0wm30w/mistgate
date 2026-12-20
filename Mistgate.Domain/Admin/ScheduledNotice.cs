namespace Mistgate.Domain.Admin;

/// <summary>
/// A server notice the operator scheduled: shown at <see cref="NextAt"/> for <see cref="DurationSeconds"/>, then every
/// <see cref="RepeatMinutes"/> (0 = once) until <see cref="EndsAt"/> (null = no end).
/// </summary>
public sealed class ScheduledNotice
{
    public long Id { get; set; }

    public string Message { get; set; } = "";

    public DateTime NextAt { get; set; }

    public int RepeatMinutes { get; set; }

    public DateTime? EndsAt { get; set; }

    public int DurationSeconds { get; set; } = 60;

    public string CreatedBy { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When it was last shown (null = not yet).</summary>
    public DateTime? LastSentAt { get; set; }
}
