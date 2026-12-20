using Mistgate.GameData;

namespace Mistgate.Game.GuildWars.Altars;

/// <summary>
/// Dark altar regeneration (DARKALTAR.Altar_RegenDay / Altar_RegenTime): a destroyed altar comes back Altar_RegenDay days
/// after the day it fell, at Altar_RegenTime (content clock). Until then no altar battle opens in that world and the
/// map shows the altar as summoning.
/// </summary>
public static class DarkAltarRegen
{
    /// <summary>When an altar destroyed at <paramref name="destroyedAt"/> (unix seconds) stands again (unix seconds).</summary>
    public static long At(GuildWarSchedule schedule, CsvRow altar, long destroyedAt)
    {
        var fallDay = schedule.Local(destroyedAt).Date;
        var regen = fallDay.AddDays(Math.Max(0, altar.Int("Altar_RegenDay"))) + GuildWarTableValues.Time(altar["Altar_RegenTime"]);

        return schedule.Unix(regen);
    }
}
