using Mistgate.Admin.Components.Shared;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

public sealed class ViewerClockTests
{
    [Fact]
    public void Times_stay_UTC_until_the_browser_names_a_zone()
    {
        var clock = new ViewerClock();

        Assert.Equal("2026-12-09 11:30", clock.Format(new DateTime(2026, 12, 9, 11, 30, 0, DateTimeKind.Utc)));
        Assert.Equal("UTC", clock.Label);
    }

    [Fact]
    public void A_browser_zone_shows_local_times_and_reads_typed_times_back_to_UTC()
    {
        var clock = new ViewerClock();

        Assert.True(clock.Use("Europe/Berlin"));

        // Berlin is UTC+1 in December.
        Assert.Equal("2026-12-09 12:30", clock.Format(new DateTime(2026, 12, 9, 11, 30, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateTime(2026, 12, 9, 11, 30, 0), clock.ToUtc(new DateTime(2026, 12, 9, 12, 30, 0)));
        Assert.Equal("Europe/Berlin", clock.Label);
    }

    [Fact]
    public void An_unknown_zone_keeps_UTC()
    {
        var clock = new ViewerClock();

        Assert.False(clock.Use("Not/AZone"));
        Assert.False(clock.Use(""));
        Assert.Equal("UTC", clock.Label);
    }
}
