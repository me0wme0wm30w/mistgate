namespace Mistgate.Admin.Players;

/// <summary>A character in search results. <see cref="Online"/> = playing on this node.</summary>
public sealed record AdminPlayerSummary(
    long CharacterId,
    string Name,
    long AccountId,
    int WorldId,
    int ClassId,
    int Level,
    bool Online,
    bool Deleted,
    DateTime? MutedUntil,
    DateTime? BannedUntil,
    DateTime? LastLoginAt);
