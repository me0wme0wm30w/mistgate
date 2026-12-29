using Mistgate.Config;
using Mistgate.Game.GuildWars;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>Status over a cycle of the real table calendars (content clock UTC+0).</summary>
public sealed class GuildWarScheduleTests
{
    private static readonly GuildWarSite Siege = new(GuildWarKind.Siege, 10101);
    private static readonly GuildWarSite StrongPoint = new(GuildWarKind.StrongPoint, 101);
    private static readonly GuildWarSite Plunder = new(GuildWarKind.Plunder, 3010);
    private static readonly GuildWarSite DarkAltar = new(GuildWarKind.DarkAltar, 101);

    private static long Utc(int year, int month, int day, int hour = 0, int minute = 0)
    {
        return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    private static GuildWarSchedule Schedule(ServerConfig? config = null)
    {
        return new GuildWarSchedule(TestServer.Data, config ?? new ServerConfig());
    }

    private static int Status(GuildWarSchedule schedule, GuildWarSite site, long at)
    {
        return GuildWarStatus.Of(schedule.Current(site, at));
    }

    [GameDataFact]
    public void Siege_cycle_auction_extension_ready_battle_and_result_until_next_auction()
    {
        // GUILD_WAR_SIEGE 10101: cycles every 4 weeks from Sun 2021-10-24; auction Thu 00:01 for 2879 min,
        // extension 360 min, AuctionEndRunTimeMinute 2390, then ServerConfig.SiegeReadyMinutes (10) and 60 min of
        // battle. Cycle of Sun 2021-11-21:
        var schedule = Schedule();

        Assert.Equal(GuildWarStatus.SiegeAuction, Status(schedule, Siege, Utc(2021, 11, 25, 0, 1)));
        Assert.Equal(GuildWarStatus.SiegeAuction, Status(schedule, Siege, Utc(2021, 11, 26, 23, 59)));
        Assert.Equal(GuildWarStatus.SiegeAuctionExtension, Status(schedule, Siege, Utc(2021, 11, 27, 0, 0)));
        Assert.Equal(GuildWarStatus.SiegeAttackerDecided, Status(schedule, Siege, Utc(2021, 11, 27, 6, 0)));
        Assert.Equal(GuildWarStatus.SiegeAttackerDecided, Status(schedule, Siege, Utc(2021, 11, 28, 21, 49)));
        Assert.Equal(GuildWarStatus.SiegeReady, Status(schedule, Siege, Utc(2021, 11, 28, 21, 50)));
        Assert.Equal(GuildWarStatus.SiegeBattle, Status(schedule, Siege, Utc(2021, 11, 28, 22, 0)));
        Assert.Equal(Utc(2021, 11, 28, 23, 0), schedule.Current(Siege, Utc(2021, 11, 28, 22, 0)).BattleEnd);
        Assert.Equal(GuildWarStatus.SiegeEnded, Status(schedule, Siege, Utc(2021, 11, 28, 23, 0)));

        // The result is held until the next auction.
        Assert.Equal(GuildWarStatus.SiegeEnded, Status(schedule, Siege, Utc(2021, 12, 23, 0, 0)));
        Assert.Equal(GuildWarStatus.SiegeAuction, Status(schedule, Siege, Utc(2021, 12, 23, 0, 1)));
    }

    [GameDataFact]
    public void Siege_timing_settings()
    {
        var config = new ServerConfig { SiegeCountAuctionExtension = false, SiegeReadyMinutes = 0 };
        var schedule = Schedule(config);

        // No extension window.
        Assert.Equal(GuildWarStatus.SiegeAttackerDecided, Status(schedule, Siege, Utc(2021, 11, 27, 0, 0)));

        // Saturday 00:00 + 2390 min.
        Assert.Equal(GuildWarStatus.SiegeBattle, Status(schedule, Siege, Utc(2021, 11, 28, 15, 50)));
    }

    [GameDataFact]
    public void Strong_point_goes_straight_back_to_protected()
    {
        // Time_UnProtection_Days_4 22:00-23:00 (Thursday)
        var schedule = Schedule();

        Assert.Equal(GuildWarStatus.StrongPointProtected, Status(schedule, StrongPoint, Utc(2024, 1, 11, 21, 59)));
        Assert.Equal(GuildWarStatus.StrongPointBattle, Status(schedule, StrongPoint, Utc(2024, 1, 11, 22, 0)));

        // Eviction time: there is no result status.
        Assert.Equal(GuildWarStatus.StrongPointProtected, Status(schedule, StrongPoint, Utc(2024, 1, 11, 23, 0)));
        Assert.Equal(GuildWarPhase.Ended, schedule.Current(StrongPoint, Utc(2024, 1, 11, 23, 0)).Phase);

        // Before Time_Dynamization.
        Assert.Equal(GuildWarStatus.StrongPointInactive, Status(schedule, StrongPoint, Utc(2021, 5, 1)));
    }

    [GameDataFact]
    public void Plunder_ready_battle_then_idle()
    {
        // Friday 22:00, ReadyTime_Sec 300, RunTime_Minute 60
        var schedule = Schedule();

        Assert.Equal(GuildWarStatus.PlunderIdle, Status(schedule, Plunder, Utc(2024, 1, 12, 21, 59)));
        Assert.Equal(GuildWarStatus.PlunderReady, Status(schedule, Plunder, Utc(2024, 1, 12, 22, 0)));
        Assert.Equal(GuildWarStatus.PlunderBattle, Status(schedule, Plunder, Utc(2024, 1, 12, 22, 5)));
        Assert.Equal(GuildWarStatus.PlunderIdle, Status(schedule, Plunder, Utc(2024, 1, 12, 23, 5)));

        // Before Contents_OpenDate.
        Assert.Equal(GuildWarStatus.PlunderNotOpen, Status(schedule, Plunder, Utc(2021, 10, 1)));
    }

    [GameDataFact]
    public void Dark_altar_battle_then_protected()
    {
        // Altar_BattleStartDayOfWeek 4 (Thursday) 22:00 for 3600 s
        var schedule = Schedule();

        Assert.Equal(GuildWarStatus.DarkAltarProtected, Status(schedule, DarkAltar, Utc(2024, 1, 11, 21, 59)));
        Assert.Equal(GuildWarStatus.DarkAltarBattle, Status(schedule, DarkAltar, Utc(2024, 1, 11, 22, 0)));
        Assert.Equal(GuildWarStatus.DarkAltarProtected, Status(schedule, DarkAltar, Utc(2024, 1, 11, 23, 0)));

        // Before Altar_UnsealTime.
        Assert.Equal(GuildWarStatus.DarkAltarSealed, Status(schedule, DarkAltar, Utc(2022, 3, 1)));
    }

    [GameDataFact]
    public void Sabuk_result_hold_is_a_setting()
    {
        var schedule = Schedule(new ServerConfig { SabukResultHoldSeconds = 3600 });
        var site = new GuildWarSite(GuildWarKind.Sabuk, 1);

        var segments = schedule.Build(site, new DateTime(2023, 1, 29));
        var finalResult = segments.Single(segment => segment.Round == 3 && segment.Phase == GuildWarPhase.Ended);

        Assert.Equal(3600, finalResult.End - finalResult.Start);
    }
}
