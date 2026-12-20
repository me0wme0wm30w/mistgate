namespace Mistgate.Domain.Guilds;

/// <summary>Diplomacy between two guilds.</summary>
public sealed class GuildRelation
{
    public long Id { get; set; }
    public long GuildId { get; set; }
    public long TargetGuildId { get; set; }
    public GuildRelationKind Kind { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
}
