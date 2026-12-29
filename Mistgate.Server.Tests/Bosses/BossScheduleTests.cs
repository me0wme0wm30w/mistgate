using Mistgate.Game.Bosses;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Bosses;

/// <summary>EVENT_TIMELINE boss rows: appearance times, weekdays, how long the boss stays, spawn chance and alarms.</summary>
public sealed class BossScheduleTests
{
    private static BossSchedule Row(int timelineId) =>
        BossSchedule.From(TestServer.Data.Table("EVENT_TIMELINE").Find("TimelineID", timelineId)!);

    private static BossSchedule Daily(TimeSpan at, int lifetimeSeconds = 0, params DayOfWeek[] days) =>
        new(1, 3, 1, 1000101, 10013, 0, at, (days.Length == 0 ? Enum.GetValues<DayOfWeek>() : days).ToHashSet(),
            lifetimeSeconds, BossSchedule.ChanceScale, null);

    [GameDataFact]
    public void A_daily_boss_row_appears_at_its_start_time_and_stays_until_killed()
    {
        var schedule = Row(30110);

        Assert.Equal(1000101, schedule.BossId);
        Assert.Equal(10013, schedule.StageId);
        Assert.Equal(TimeSpan.FromHours(10), schedule.StartTime);
        Assert.Equal(0, schedule.LifetimeSeconds);
        Assert.Equal(7, schedule.Days.Count);
        Assert.Null(schedule.EndOf(new DateTime(2026, 1, 1, 10, 0, 0)));
    }

    [GameDataFact]
    public void A_row_with_a_delete_delay_leaves_after_it_and_announces_itself()
    {
        var schedule = Row(7003);

        Assert.Equal(14400, schedule.LifetimeSeconds);
        Assert.Equal(1000, schedule.SpawnChance);
        Assert.Equal(new BossAlarm(BossAlarm.EveryWorldRange, 1120701, 1120702, 1270005), schedule.Alarm);

        var start = new DateTime(2026, 1, 1, 19, 0, 0);
        Assert.Equal(start.AddHours(4), schedule.EndOf(start));
        Assert.True(schedule.IsOpen(start, start.AddHours(3)));
        Assert.False(schedule.IsOpen(start, start.AddHours(4)));
    }

    [Fact]
    public void The_latest_and_next_appearance_follow_the_start_time()
    {
        var schedule = Daily(TimeSpan.FromHours(10));
        var morning = new DateTime(2026, 3, 4, 9, 0, 0);

        Assert.Equal(new DateTime(2026, 3, 3, 10, 0, 0), schedule.LatestStart(morning));
        Assert.Equal(new DateTime(2026, 3, 4, 10, 0, 0), schedule.NextStart(morning));
        Assert.Equal(new DateTime(2026, 3, 4, 10, 0, 0), schedule.LatestStart(morning.AddHours(1)));
    }

    [Fact]
    public void Only_allowed_weekdays_have_appearances()
    {
        // 2026-03-04 is a Wednesday.
        var schedule = Daily(TimeSpan.FromHours(10), 0, DayOfWeek.Monday);
        var wednesday = new DateTime(2026, 3, 4, 12, 0, 0);

        Assert.Equal(new DateTime(2026, 3, 2, 10, 0, 0), schedule.LatestStart(wednesday));
        Assert.Equal(new DateTime(2026, 3, 9, 10, 0, 0), schedule.NextStart(wednesday));
    }
}
