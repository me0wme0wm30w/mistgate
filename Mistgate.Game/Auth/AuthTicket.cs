namespace Mistgate.Game.Auth;

/// <summary>
/// A one-shot redirect key: account, optional selected character, the world the key was issued for (0 = unknown) and
/// when it was issued (unix seconds; 0 = unknown).
/// </summary>
public sealed record AuthTicket(long AccountId, long? CharacterId, DateTime ExpiresAt, int WorldId = 0, long IssuedAt = 0);
