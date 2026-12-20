using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>
/// The siege eve events of a castle's current siege cycle (GUILD_WAR_SIEGE.SiegeEve_*_StartDay / _EndDay): event items,
/// event drops, the item collection and the two cheering user events. Days count from the cycle's first day (day 0, like
/// AuctionStartDayOfWeek) and an event runs to the end of its end day; an end day before the start day (or 0) runs the
/// event until the cycle's siege battle is over. Event types are numbered in the table's column order, from 1.
/// </summary>
public static class SiegeEveCalendar
{
    private const int DaysPerWeek = 7;

    private static readonly string[] EventColumns =
    [
        "SiegeEve_Item",
        "SiegeEve_EventDrop",
        "SiegeEve_ItemColection",
        "SiegeEve_UserEvent501",
        "SiegeEve_UserEvent502",
    ];

    /// <summary>The events of the cycle running at <paramref name="now"/> (none before the siege opens).</summary>
    public static List<_siege_event_info> Events(GuildWarSchedule schedule, CsvRow siege, long now)
    {
        var siegeTid = siege.Int("SiegeId");
        var cycleStart = CycleStart(schedule, siege, now);

        var cycle = schedule.Build(new GuildWarSite(GuildWarKind.Siege, siegeTid), cycleStart);
        var battle = cycle.FirstOrDefault(segment => segment.Phase == GuildWarPhase.Battle);
        if (battle is null)
        {
            return [];
        }

        var events = new List<_siege_event_info>();

        for (var i = 0; i < EventColumns.Length; i++)
        {
            var startDay = siege.Int($"{EventColumns[i]}_StartDay");
            var endDay = siege.Int($"{EventColumns[i]}_EndDay");
            if (startDay <= 0 && endDay <= 0)
            {
                continue;
            }

            var end = endDay >= startDay ? schedule.Unix(cycleStart.AddDays(endDay + 1)) : battle.End;

            events.Add(new _siege_event_info
            {
                SiegeTid = siegeTid,
                SiegeEventType = i + 1,
                StartTime = (ulong)schedule.Unix(cycleStart.AddDays(startDay)),
                EndTime = (ulong)end,
            });
        }

        return events;
    }

    /// <summary>First day (content clock midnight) of the siege cycle running at <paramref name="now"/>.</summary>
    public static DateTime CycleStart(GuildWarSchedule schedule, CsvRow siege, long now)
    {
        var anchor = GuildWarTableValues.Date(siege["AuctionOpenStartWeek"]);
        var periodDays = DaysPerWeek * Math.Max(1, siege.Int("AuctionStartWeekInterval"));
        var cycle = Math.Max(0, (long)Math.Floor((schedule.Local(now) - anchor).TotalDays / periodDays));

        return anchor.AddDays(cycle * periodDays);
    }
}
