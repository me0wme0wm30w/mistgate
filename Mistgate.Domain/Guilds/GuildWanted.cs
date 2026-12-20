namespace Mistgate.Domain.Guilds;

/// <summary>A wanted (bounty) target registered by a guild.</summary>
public sealed class GuildWanted
{
    public long Id { get; set; }
    public long GuildId { get; set; }
    public long TargetCharacterId { get; set; }
    public int Grade { get; set; }
    public int KillCountLimit { get; set; }
    public int KillCount { get; set; }
    public DateTime EndAt { get; set; }
}
