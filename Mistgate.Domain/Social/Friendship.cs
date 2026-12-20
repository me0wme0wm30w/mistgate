namespace Mistgate.Domain.Social;

/// <summary>
/// One direction of a friendship (both directions are stored, so each side has its own favorite flag).
/// </summary>
public sealed class Friendship
{
    public long CharacterId { get; set; }
    public long FriendId { get; set; }
    public bool Favorite { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
