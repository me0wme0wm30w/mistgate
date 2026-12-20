namespace Mistgate.Domain.Social;

/// <summary>A pending friend invite from <see cref="SenderId"/> to <see cref="ReceiverId"/>.</summary>
public sealed class FriendRequest
{
    public long SenderId { get; set; }
    public long ReceiverId { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
}
