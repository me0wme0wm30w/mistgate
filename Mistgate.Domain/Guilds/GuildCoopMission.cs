namespace Mistgate.Domain.Guilds;

/// <summary>
/// A guild's cooperative mission period: the mission group it is working on (GUILD_COOP_MISSION_GROUP), the coop
/// points gathered toward that group's NeedCoopPoint and the missions currently offered on the guild board.
/// </summary>
public sealed class GuildCoopMission
{
    public long GuildId { get; set; }

    public int GroupId { get; set; }

    public long Point { get; set; }

    /// <summary>GUILD_COOP_MISSION ids on the board, comma separated.</summary>
    public string MissionIds { get; set; } = "";

    /// <summary>Unix seconds when the current group started.</summary>
    public long StartedAt { get; set; }
}
