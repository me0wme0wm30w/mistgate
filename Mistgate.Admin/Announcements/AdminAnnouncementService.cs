using Microsoft.EntityFrameworkCore;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Outcomes;
using Mistgate.Domain.Admin;
using Mistgate.Game.Chatting;
using Mistgate.Persistence;

namespace Mistgate.Admin.Announcements;

/// <summary>
/// Server notices (the banner every online player sees): sent now, or scheduled once / repeating. Scheduled notices
/// are sent by <see cref="AdminNoticeScheduler"/> through <see cref="SendDueAsync"/>.
/// </summary>
public sealed class AdminAnnouncementService(GameDbContext db, ServerNoticeRegistry notices, AdminAuditService audit)
{
    public const int MaxMessageLength = 500;
    public const int MaxDurationSeconds = 3600;

    private DbSet<ScheduledNotice> Scheduled => db.Set<ScheduledNotice>();

    public async Task<AdminOutcome<AdminNoticeResult>> SendNowAsync(AdminNoticeRequest request, string actor)
    {
        if (Problem(request.Message, request.DurationSeconds) is { } problem)
        {
            return AdminOutcome<AdminNoticeResult>.Invalid(problem);
        }

        var recipients = await notices.SendEverywhereAsync(request.Message.Trim(), Seconds(request.DurationSeconds));
        await audit.WriteAsync(actor, AdminActions.NoticeSend, "notice", null, request.Message.Trim());

        return AdminOutcome<AdminNoticeResult>.Ok(new AdminNoticeResult(recipients));
    }

    public async Task<List<AdminScheduledNoticeView>> ListScheduledAsync()
    {
        var scheduled = await Scheduled.AsNoTracking().OrderBy(notice => notice.NextAt).ToListAsync();

        return scheduled.Select(AdminScheduledNoticeView.From).ToList();
    }

    public async Task<AdminOutcome<AdminScheduledNoticeView>> ScheduleAsync(AdminScheduleRequest request, string actor)
    {
        var problem = Problem(request.Message, request.DurationSeconds)
            ?? (request.RepeatMinutes < 0 ? "repeat minutes must not be negative" : null)
            ?? (request.EndsAt is { } end && end <= request.StartsAt ? "the end must come after the start" : null);
        if (problem is not null)
        {
            return AdminOutcome<AdminScheduledNoticeView>.Invalid(problem);
        }

        var notice = new ScheduledNotice
        {
            Message = request.Message.Trim(),
            NextAt = ToUtc(request.StartsAt),
            RepeatMinutes = request.RepeatMinutes,
            EndsAt = request.EndsAt is { } endsAt ? ToUtc(endsAt) : null,
            DurationSeconds = request.DurationSeconds,
            CreatedBy = actor,
        };

        Scheduled.Add(notice);
        await db.SaveChangesAsync();
        await audit.WriteAsync(actor, AdminActions.NoticeSchedule, $"notice:{notice.Id}", null, notice.Message,
            $"at {notice.NextAt:O}, every {notice.RepeatMinutes} min");

        return AdminOutcome<AdminScheduledNoticeView>.Ok(AdminScheduledNoticeView.From(notice));
    }

    public async Task<AdminOutcome<AdminScheduledNoticeView>> CancelAsync(long id, string actor)
    {
        if (await Scheduled.FirstOrDefaultAsync(notice => notice.Id == id) is not { } notice)
        {
            return AdminOutcome<AdminScheduledNoticeView>.NotFound("no such scheduled notice");
        }

        Scheduled.Remove(notice);
        await db.SaveChangesAsync();
        await audit.WriteAsync(actor, AdminActions.NoticeCancel, $"notice:{id}", notice.Message);

        return AdminOutcome<AdminScheduledNoticeView>.Ok(AdminScheduledNoticeView.From(notice));
    }

    /// <summary>Send every scheduled notice that is due, then move it to its next time or drop it. Returns how many.</summary>
    public async Task<int> SendDueAsync(DateTime utcNow)
    {
        var due = await Scheduled.Where(notice => notice.NextAt <= utcNow).ToListAsync();

        foreach (var notice in due)
        {
            await notices.SendEverywhereAsync(notice.Message, Seconds(notice.DurationSeconds));
            notice.LastSentAt = utcNow;

            var next = NextAfter(notice, utcNow);
            if (next is null)
            {
                Scheduled.Remove(notice);
                continue;
            }

            notice.NextAt = next.Value;
        }

        await db.SaveChangesAsync();

        return due.Count;
    }

    /// <summary>The next showing after <paramref name="utcNow"/> (missed showings are skipped); null = done.</summary>
    private static DateTime? NextAfter(ScheduledNotice notice, DateTime utcNow)
    {
        if (notice.RepeatMinutes <= 0)
        {
            return null;
        }

        var period = TimeSpan.FromMinutes(notice.RepeatMinutes);
        var missed = (long)((utcNow - notice.NextAt) / period) + 1;
        var next = notice.NextAt + period * missed;

        return notice.EndsAt is { } end && next > end ? null : next;
    }

    private static string? Problem(string? message, int durationSeconds)
    {
        if (string.IsNullOrWhiteSpace(message) || message.Trim().Length > MaxMessageLength)
        {
            return $"message must be 1-{MaxMessageLength} characters";
        }

        return durationSeconds is < 1 or > MaxDurationSeconds
            ? $"duration must be 1-{MaxDurationSeconds} seconds"
            : null;
    }

    private static TimeSpan Seconds(int seconds) => TimeSpan.FromSeconds(seconds);

    private static DateTime ToUtc(DateTime time) => time.Kind == DateTimeKind.Local
        ? time.ToUniversalTime()
        : DateTime.SpecifyKind(time, DateTimeKind.Utc);
}
