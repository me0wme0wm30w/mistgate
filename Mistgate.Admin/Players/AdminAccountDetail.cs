namespace Mistgate.Admin.Players;

/// <summary>A player account: its login identity, ban state and characters.</summary>
public sealed record AdminAccountDetail(
    long AccountId,
    string Login,
    DateTime CreatedAt,
    DateTime? LastLoginAt,
    DateTime? BannedUntil,
    string? BanReason,
    IReadOnlyList<AdminPlayerSummary> Characters);
