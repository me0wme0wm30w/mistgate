namespace Mistgate.Game.Party;

/// <summary>A pending party invite (or, when <see cref="IsEnterRequest"/>, a request to join addressed to the leader).</summary>
public sealed record PartyInvite(long FromId, long ToId, long PartyUid, DateTime ExpiresAt, bool IsEnterRequest = false)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    public bool Expired => DateTime.UtcNow > ExpiresAt;
}
