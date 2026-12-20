using Mistgate.Domain.Quests;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// Daily and weekly clear counts of a taken cooperative mission: they count clears since the last daily / weekly
/// reset, so a clear made before that reset no longer counts.
/// </summary>
public static class CoopClearCounters
{
    /// <summary>Zero the counts whose reset has passed since the mission was last cleared.</summary>
    public static void Refresh(CharacterCoopMission mission, long lastDailyReset, long lastWeeklyReset)
    {
        if (mission.ClearedAt < lastDailyReset)
        {
            mission.ClearCount = 0;
        }

        if (mission.ClearedAt < lastWeeklyReset)
        {
            mission.WeekClearCount = 0;
        }
    }

    /// <summary>Clears a character made today over all its missions.</summary>
    public static int Today(IEnumerable<CharacterCoopMission> missions, long lastDailyReset)
    {
        return missions
            .Where(mission => mission.ClearedAt >= lastDailyReset)
            .Sum(mission => mission.ClearCount);
    }

    /// <summary>Count one clear at <paramref name="now"/>.</summary>
    public static void AddClear(CharacterCoopMission mission, long now)
    {
        mission.ClearCount++;
        mission.WeekClearCount++;
        mission.PeriodClearCount++;
        mission.ClearedAt = now;
        mission.UpdatedAt = now;
    }
}
