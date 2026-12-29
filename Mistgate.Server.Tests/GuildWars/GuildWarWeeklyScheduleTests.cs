using Mistgate.Config;
using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>
/// Weekly wars come back every week, segments are half-open, forced runs store their results apart, and siege entry
/// while ready ignores the battle's end.
/// </summary>
public sealed class GuildWarWeeklyScheduleTests
{
    private static readonly GuildWarSchedule Schedule = new(TestServer.Data, new ServerConfig());

    private static long Utc(int year, int month, int day, int hour, int minute)
    {
        return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    private static int Status(GuildWarKind kind, int siteId, long at)
    {
        return GuildWarStatus.Of(Schedule.Current(new GuildWarSite(kind, siteId), at));
    }

    // Each a week after the battle checked in GuildWarScheduleTests.
    [GameDataTheory]
    [InlineData(GuildWarKind.Plunder, 3010, 19, GuildWarStatus.PlunderBattle)]
    [InlineData(GuildWarKind.StrongPoint, 101, 18, GuildWarStatus.StrongPointBattle)]
    [InlineData(GuildWarKind.DarkAltar, 101, 18, GuildWarStatus.DarkAltarBattle)]
    public void Weekly_wars_fight_again_the_next_week(GuildWarKind kind, int siteId, int day, int status)
    {
        // Skipped when the tables are not populated.
        if (TestServer.Data.Table("GUILD_WAR_PLUNDER").Rows.Count == 0) return;

        Assert.Equal(status, Status(kind, siteId, Utc(2024, 1, day, 22, 30)));
    }

    [GameDataFact]
    public void A_weekly_war_is_quiet_the_day_after_its_battle()
    {
        if (TestServer.Data.Table("GUILD_WAR_PLUNDER").Rows.Count == 0) return;

        Assert.Equal(GuildWarStatus.PlunderIdle, Status(GuildWarKind.Plunder, 3010, Utc(2024, 1, 13, 22, 30)));
    }

    [GameDataFact]
    public void The_current_segment_contains_its_start_but_not_its_end()
    {
        var site = new GuildWarSite(GuildWarKind.Plunder, 3010);
        var battle = Schedule.Current(site, Utc(2024, 1, 12, 22, 30));

        Assert.True(battle.Contains(battle.Start));
        Assert.False(battle.Contains(battle.End));
        Assert.NotEqual(battle.Key, Schedule.Current(site, battle.End).Key);
    }

    [Fact]
    public void A_forced_run_stores_its_results_under_the_negated_cycle()
    {
        var segment = new GuildWarSegment(GuildWarKind.Siege, 10101, 1, GuildWarPhase.Battle, 0, 100, 5000, 0, 100);

        Assert.Equal(5000, segment.ResultCycle);
        Assert.Equal(-5000, (segment with { Forced = true }).ResultCycle);
        Assert.NotEqual(segment.Key, (segment with { Forced = true }).Key);
    }

    [Fact]
    public void Siege_entry_while_ready_is_open_however_close_the_battle_end_is()
    {
        var ready = new GuildWarSegment(GuildWarKind.Siege, 10101, 1, GuildWarPhase.Ready, 0, 100, 0, 100, 160);

        Assert.Equal(PacketError.None, SiegeEntryRules.Check(ready, 99));
    }
}
