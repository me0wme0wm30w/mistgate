namespace Mistgate.Domain.Guilds;

/// <summary>A guild's guild-tournament application and skill setup.</summary>
public sealed class GuildTournamentEntry
{
    public long GuildId { get; set; }
    public int Num { get; set; }
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;

    /// <summary>"skillTid:skillIndex;..."</summary>
    public string Skills { get; set; } = "";

    public int SkillPoint { get; set; }
}
