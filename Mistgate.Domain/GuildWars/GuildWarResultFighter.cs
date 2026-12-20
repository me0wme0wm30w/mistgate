namespace Mistgate.Domain.GuildWars;

/// <summary>One fighter's final score in a settled guild war battle (<see cref="GuildWarResult.Fighters"/>).</summary>
public sealed class GuildWarResultFighter
{
    public long Id { get; set; }
    public long ResultId { get; set; }
    public long CharacterId { get; set; }
    public string Name { get; set; } = "";
    public long GuildId { get; set; }
    public int Camp { get; set; }
    public int ClassId { get; set; }
    public uint PlayerKill { get; set; }
    public uint Occupation { get; set; }
    public uint MonsterKill { get; set; }

    /// <summary>Unix seconds of the first point (ranking tie-break).</summary>
    public long FirstScoreAt { get; set; }

    public uint Total => PlayerKill + Occupation + MonsterKill;
}
