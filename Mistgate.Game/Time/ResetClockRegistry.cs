using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Game.World;
using Mistgate.GameData;

namespace Mistgate.Game.Time;

/// <summary>
/// Server clock for daily / weekly content resets. Boundaries: every day at <see cref="ServerConfig.DailyResetHourUtc"/>,
/// weekly at that hour on SYSTEM_DATA.WEEKLY_SETTLEMENT_WEEKDAY (0 = Monday). The reset itself is per character and
/// idempotent (<see cref="ResetService"/> stores the applied boundary on the profile): it runs when a player enters the
/// world and, for everyone online, when a boundary passes (a one-minute timer started lazily on first use). Dungeon
/// tickets refill at their own DUNGEON_TICKET.ResetTimeHour; crossing one of those pushes fresh ticket counts.
/// Restart: transient; resets are re-evaluated against the clock for every character entering the world.
/// </summary>
public sealed class ResetClockRegistry(
    IServiceScopeFactory scopes,
    WorldService world,
    ServerConfig config,
    GameTables data,
    TimeProvider time,
    ILogger<ResetClockRegistry> log)
{
    private const int SecondsPerDay = 86400;

    /// <summary>DUNGEON_TICKET.ResetType of tickets refilled every day.</summary>
    private const int DailyTicketReset = 1;

    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);

    /// <summary>Catch-ups of players who entered, still running.</summary>
    private readonly ConcurrentDictionary<Task, byte> _catchUps = new();

    private int _started;
    private long _lastDaily;
    private long _lastWeekly;
    private long _lastTicket;

    public int DailyHour => Math.Clamp(config.DailyResetHourUtc, 0, 23);

    /// <summary>Weekly reset day as .NET DayOfWeek (the table counts from Monday = 0).</summary>
    public DayOfWeek WeeklyDay
    {
        get
        {
            var mondayBased = data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int("WEEKLY_SETTLEMENT_WEEKDAY") ?? 0;

            return (DayOfWeek)((mondayBased + 1) % 7);
        }
    }

    /// <summary>Most recent daily reset moment at or before <paramref name="now"/> (unix seconds).</summary>
    public long LastDaily(long now) => LastAt(now, DailyHour, 0);

    /// <summary>Most recent weekly reset moment at or before <paramref name="now"/>.</summary>
    public long LastWeekly(long now)
    {
        var moment = DateTimeOffset.FromUnixTimeSeconds(LastDaily(now)).UtcDateTime;
        while (moment.DayOfWeek != WeeklyDay)
        {
            moment = moment.AddDays(-1);
        }

        return new DateTimeOffset(moment, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    public long NextDaily(long now) => LastDaily(now) + SecondsPerDay;

    /// <summary>
    /// Latest of the DUNGEON_TICKET daily refill moments (ResetTimeHour:ResetTimeMin) at or before now.
    /// </summary>
    public long LastTicketRefill(long now)
    {
        return data.Table("DUNGEON_TICKET").Rows
            .Where(row => row.Int("ResetType") == DailyTicketReset)
            .Select(row => LastAt(
                now,
                Math.Clamp(row.Int("ResetTimeHour"), 0, 23),
                Math.Clamp(row.Int("ResetTimeMin"), 0, 59)))
            .DefaultIfEmpty(0)
            .Max();
    }

    /// <summary>
    /// A player entered a zone: catch its character up with missed resets, and make sure the clock runs.
    /// </summary>
    public void OnPlayerEntered(PlayerEntity player)
    {
        Start();

        var catchUp = Task.Run(() => ApplyAsync(player));
        _catchUps[catchUp] = 0;
        _ = catchUp.ContinueWith(done => _catchUps.TryRemove(done, out _), TaskScheduler.Default);
    }

    /// <summary>Completes once every catch-up of an entered player started so far has finished.</summary>
    public Task CatchUpsDoneAsync() => Task.WhenAll(_catchUps.Keys);

    /// <summary>Start the periodic boundary check (idempotent).</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        var now = UnixTime.Now;
        (_lastDaily, _lastWeekly, _lastTicket) = (LastDaily(now), LastWeekly(now), LastTicketRefill(now));

        _ = Task.Run(RunAsync);

        log.LogInformation("reset clock: daily {Hour}:00 UTC, weekly {Day}; next daily reset {Next:u}",
            DailyHour, WeeklyDay, DateTimeOffset.FromUnixTimeSeconds(NextDaily(now)));
    }

    /// <summary>One check: apply passed daily/weekly boundaries and ticket refills to every online character.</summary>
    public async Task TickAsync()
    {
        var now = UnixTime.Now;
        var (daily, weekly, ticket) = (LastDaily(now), LastWeekly(now), LastTicketRefill(now));

        var weeklyDue = weekly != _lastWeekly;
        var resetDue = daily != _lastDaily || weeklyDue;
        var ticketDue = ticket != _lastTicket;
        (_lastDaily, _lastWeekly, _lastTicket) = (daily, weekly, ticket);

        if (!resetDue && !ticketDue)
        {
            return;
        }

        log.LogInformation(
            "reset clock: boundary passed (daily={Daily} weekly={Weekly} tickets={Tickets}), {Count} online",
            resetDue, weeklyDue, ticketDue, world.Online.Count());

        foreach (var player in world.Online.ToList())
        {
            await ApplyAsync(player, forcePush: ticketDue);
        }
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);
        while (await timer.WaitForNextTickAsync())
        {
            try
            {
                await TickAsync();
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "reset clock: tick failed");
            }
        }
    }

    private async Task ApplyAsync(PlayerEntity player, bool forcePush = false)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var resets = scope.ServiceProvider.GetRequiredService<ResetService>();
            await resets.ApplyAsync(player.CharacterId, player, forcePush);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "reset clock: reset of {Name} failed", player.Name);
        }
    }

    private static long LastAt(long now, int hour, int minute)
    {
        var current = DateTimeOffset.FromUnixTimeSeconds(now);
        var at = new DateTimeOffset(current.Year, current.Month, current.Day, hour, minute, 0, TimeSpan.Zero);

        if (at > current)
        {
            at = at.AddDays(-1);
        }

        return at.ToUnixTimeSeconds();
    }
}
