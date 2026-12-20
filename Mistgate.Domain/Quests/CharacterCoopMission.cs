namespace Mistgate.Domain.Quests;

/// <summary>
/// A guild cooperative mission a character has taken (one row per GUILD_COOP_MISSION id): its progress while open and
/// how often the character has cleared it today, this week and during the guild's current mission group.
/// </summary>
public sealed class CharacterCoopMission
{
    public long CharacterId { get; set; }

    public int MissionId { get; set; }

    /// <summary>The guild the mission was taken for; it is void once the character is in another guild.</summary>
    public long GuildId { get; set; }

    public int GroupId { get; set; }

    public QuestState State { get; set; }

    public int Count { get; set; }

    /// <summary>quest_type the client used when it took the mission (echoed on counter updates).</summary>
    public int QuestType { get; set; }

    public int ClearCount { get; set; }

    public int WeekClearCount { get; set; }

    public int PeriodClearCount { get; set; }

    /// <summary>Unix seconds of the last change (accept, progress, clear).</summary>
    public long UpdatedAt { get; set; }

    /// <summary>Unix seconds of the last clear; daily and weekly clear counts restart after the next reset.</summary>
    public long ClearedAt { get; set; }
}
