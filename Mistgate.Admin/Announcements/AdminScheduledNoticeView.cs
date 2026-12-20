using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Announcements;

/// <summary>A scheduled notice as the panel lists it.</summary>
public sealed record AdminScheduledNoticeView(
    long Id,
    string Message,
    DateTime NextAt,
    int RepeatMinutes,
    DateTime? EndsAt,
    int DurationSeconds,
    string CreatedBy,
    DateTime CreatedAt,
    DateTime? LastSentAt)
{
    public static AdminScheduledNoticeView From(ScheduledNotice notice) => new(
        notice.Id,
        notice.Message,
        notice.NextAt,
        notice.RepeatMinutes,
        notice.EndsAt,
        notice.DurationSeconds,
        notice.CreatedBy,
        notice.CreatedAt,
        notice.LastSentAt);
}
