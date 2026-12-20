using Mistgate.GameData.Quests;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// A game event a guild mission (cooperative or daily) can count: the mission type it feeds, the value compared with
/// MissionTarget (stage type, monster grade, gather type, quest type, contents id) and, for contents rows, the detail
/// compared with Parameter2 (e.g. the cleared dungeon's difficulty group).
/// </summary>
public sealed record CoopMissionEvent(QuestMissionType Type, int Target, int Detail = 0)
{
    /// <summary>The event counts for a mission row: same type and target, and the detail when the row names one.</summary>
    public bool CountsFor(QuestMissionType type, int target, int detail)
    {
        return Type == type && Target == target && (detail == 0 || Detail == detail);
    }
}
