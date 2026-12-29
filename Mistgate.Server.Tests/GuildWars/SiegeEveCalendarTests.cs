using Mistgate.Config;
using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>Siege eve event windows of the real siege table (content clock UTC+0).</summary>
public sealed class SiegeEveCalendarTests
{
    private const int SiegeId = 10101;

    private static long Utc(int year, int month, int day, int hour = 0, int minute = 0)
    {
        return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    [GameDataFact]
    public void Events_follow_the_table_days_of_the_running_cycle_and_the_open_ended_one_lasts_until_the_battle_ends()
    {
        if (TestServer.Data.Table("GUILD_WAR_SIEGE").Find("SiegeId", SiegeId) is not { } siege) return;

        // Cycle of Sun 2021-11-21: item event days 1-5, cheering event 502 from day 7 (battle day, 22:00-23:00) on.
        var schedule = new GuildWarSchedule(TestServer.Data, new ServerConfig());
        var events = SiegeEveCalendar.Events(schedule, siege, Utc(2021, 11, 24, 12));

        Assert.Equal(5, events.Count);
        Assert.All(events, entry => Assert.Equal(SiegeId, entry.SiegeTid));

        var item = events.Single(entry => entry.SiegeEventType == 1);
        Assert.Equal((ulong)Utc(2021, 11, 22), item.StartTime);
        Assert.Equal((ulong)Utc(2021, 11, 27), item.EndTime);

        var cheering = events.Single(entry => entry.SiegeEventType == 5);
        Assert.Equal((ulong)Utc(2021, 11, 28), cheering.StartTime);
        Assert.Equal((ulong)Utc(2021, 11, 28, 23), cheering.EndTime);
    }

    [GameDataFact]
    public void The_next_cycle_brings_new_windows()
    {
        if (TestServer.Data.Table("GUILD_WAR_SIEGE").Find("SiegeId", SiegeId) is not { } siege) return;

        var schedule = new GuildWarSchedule(TestServer.Data, new ServerConfig());
        var events = SiegeEveCalendar.Events(schedule, siege, Utc(2021, 12, 20));

        var item = events.Single(entry => entry.SiegeEventType == 1);
        Assert.Equal((ulong)Utc(2021, 12, 20), item.StartTime);
    }

    [GameDataFact]
    public async Task The_event_list_is_pushed_when_a_window_opens_or_closes()
    {
        if (TestServer.Data.Table("GUILD_WAR_SIEGE").Find("SiegeId", SiegeId) is null) return;

        await using var server = await TestServer.StartAsync();
        var siegeEve = server.Get<SiegeEveRegistry>();

        // Sun 2021-11-21 (day 0): the first step only takes note, nothing changes within the day.
        Assert.False(await siegeEve.TickAsync(Utc(2021, 11, 21, 12)));
        Assert.False(await siegeEve.TickAsync(Utc(2021, 11, 21, 13)));

        // Mon 2021-11-22: the day-1 windows open.
        Assert.True(await siegeEve.TickAsync(Utc(2021, 11, 22, 0, 1)));
        Assert.False(await siegeEve.TickAsync(Utc(2021, 11, 22, 6)));

        // Sat 2021-11-27: the day 1-5 windows have closed.
        Assert.True(await siegeEve.TickAsync(Utc(2021, 11, 27, 0, 1)));
    }
}
