using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.GameData;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// Dead Valley seasons from SEASON_SCHEDULER (the row linked to the valley: SeasonLinkContentsType 1 with
/// SeasonContentsRulesId = DEAD_VALLEY_INFO.InfoId): seasons of LoopSeasonOpenTerm days follow each other from SeasonStart
/// (UTC), numbered from 1. Without that row a season is a calendar month (id yyyymm). Season scores are kept per season,
/// so every season starts from zero.
/// Season end: once a season is over and its reward hour (SeasonRewardTimeUTC, the first such hour at or after the end)
/// has come, <see cref="DeadValleySeasonRewardService"/> mails the season ranking rewards; a one-minute check started at
/// server start (<see cref="Start"/>) does it, whether or not anyone is online.
/// Restart: the paid seasons are recorded per character in the database, so a restart (even in the middle of paying)
/// pays only what is still owed.
/// </summary>
public sealed class DeadValleySeasonRegistry(
    GameTables data,
    DeadValleyRulesRegistry rules,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<DeadValleySeasonRegistry> log)
{
    private const int DeadValleyLink = 1;
    private const int MonthIdFactor = 100;
    private const long SecondsPerDay = 86400, SecondsPerHour = 3600;

    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);

    private int _started;

    /// <summary>The current season once nothing is left to pay for the seasons before it.</summary>
    private int _settledFor;

    /// <summary>The SEASON_SCHEDULER row of the valley (null = calendar-month seasons).</summary>
    public CsvRow? Schedule
    {
        get
        {
            var infoId = rules.Info?.Int("InfoId") ?? 0;

            return data.Table("SEASON_SCHEDULER").Rows.FirstOrDefault(row =>
                row.Int("SeasonLinkContentsType") == DeadValleyLink && row.Int("SeasonContentsRulesId") == infoId);
        }
    }

    public DeadValleySeason Current(DateTime now)
    {
        if (Loop() is not { } loop)
        {
            return ById(now.Year * MonthIdFactor + now.Month);
        }

        var elapsed = new DateTimeOffset(now, TimeSpan.Zero).ToUnixTimeSeconds() - loop.Start;

        return ById((int)Math.Floor(elapsed / (double)loop.Term) + 1);
    }

    public DeadValleySeason ById(int id)
    {
        if (Loop() is { } loop)
        {
            var start = loop.Start + (id - 1L) * loop.Term;
            return new DeadValleySeason(id, start, start + loop.Term - 1);
        }

        var month = new DateTime(id / MonthIdFactor, Math.Clamp(id % MonthIdFactor, 1, 12), 1, 0, 0, 0, DateTimeKind.Utc);
        var monthStart = new DateTimeOffset(month).ToUnixTimeSeconds();

        return new DeadValleySeason(id, monthStart, new DateTimeOffset(month.AddMonths(1)).ToUnixTimeSeconds() - 1);
    }

    /// <summary>When the season's ranking rewards go out (unix seconds).</summary>
    public long RewardTime(DeadValleySeason season)
    {
        var over = season.End + 1;
        if (Schedule is not { } schedule)
        {
            return over;
        }

        var hour = Math.Clamp(schedule.Int("SeasonRewardTimeUTC"), 0, 23);
        var sameDay = over - over % SecondsPerDay + hour * SecondsPerHour;

        return sameDay >= over ? sameDay : sameDay + SecondsPerDay;
    }

    /// <summary>Start the season-end check (idempotent).</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        _ = Task.Run(RunAsync);
    }

    /// <summary>Pay every ended season whose reward time has come and that still owes rewards.</summary>
    public async Task TickAsync(DateTime now)
    {
        var current = Current(now);
        if (_settledFor == current.Id)
        {
            return;
        }

        using var scope = scopes.CreateScope();
        var payer = scope.ServiceProvider.GetRequiredService<DeadValleySeasonRewardService>();

        var owing = await payer.UnpaidSeasonsAsync(current.Id);
        var nowSeconds = new DateTimeOffset(now, TimeSpan.Zero).ToUnixTimeSeconds();
        var due = owing.Where(seasonId => nowSeconds >= RewardTime(ById((int)seasonId))).ToList();

        foreach (var seasonId in due)
        {
            var mailed = await payer.PayAsync(seasonId);
            log.LogInformation("dead valley: season {Season} ranking rewards mailed to {Count} characters", seasonId, mailed);
        }

        if (due.Count == owing.Count)
        {
            _settledFor = current.Id;
        }
    }

    private (long Start, long Term)? Loop()
    {
        if (Schedule is not { } schedule || schedule.Int("LoopSeasonOpenTerm") <= 0)
        {
            return null;
        }

        var styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
        if (!DateTime.TryParseExact(schedule["SeasonStart"], "yyyy-MM-dd HH", CultureInfo.InvariantCulture, styles, out var start))
        {
            return null;
        }

        var startSeconds = new DateTimeOffset(start, TimeSpan.Zero).ToUnixTimeSeconds();

        return (startSeconds, schedule.Int("LoopSeasonOpenTerm") * SecondsPerDay);
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);

        do
        {
            try
            {
                await TickAsync(DateTime.UtcNow);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "dead valley: season reward check failed");
            }
        }
        while (await timer.WaitForNextTickAsync());
    }
}
