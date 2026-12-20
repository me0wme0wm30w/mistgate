namespace Mistgate.Admin.Announcements;

/// <summary>
/// A scheduled server notice: first shown at <see cref="StartsAt"/> (UTC), then every <see cref="RepeatMinutes"/>
/// (0 = once) until <see cref="EndsAt"/> (null = no end), each time for <see cref="DurationSeconds"/>.
/// </summary>
public sealed record AdminScheduleRequest(
    string Message,
    DateTime StartsAt,
    int RepeatMinutes = 0,
    DateTime? EndsAt = null,
    int DurationSeconds = 60);
