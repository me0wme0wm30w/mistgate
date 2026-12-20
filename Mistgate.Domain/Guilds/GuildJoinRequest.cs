namespace Mistgate.Domain.Guilds;

/// <summary>A pending invite (guild to character) or application (character to guild).</summary>
public sealed class GuildJoinRequest
{
    public long Id { get; set; }
    public long GuildId { get; set; }
    public long CharacterId { get; set; }
    public GuildJoinRequestKind Kind { get; set; }
    public long RequestedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
