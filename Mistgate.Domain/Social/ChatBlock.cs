namespace Mistgate.Domain.Social;

/// <summary>
/// Chat block list entry: <see cref="CharacterId"/> does not want messages from <see cref="BlockedId"/>.
/// </summary>
public sealed class ChatBlock
{
    public long CharacterId { get; set; }
    public long BlockedId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
