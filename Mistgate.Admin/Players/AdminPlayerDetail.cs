namespace Mistgate.Admin.Players;

/// <summary>A character in full: summary, progress, location, currencies and inventory.</summary>
public sealed record AdminPlayerDetail(
    AdminPlayerSummary Summary,
    long Exp,
    int CombatPoint,
    int PlaytimeSeconds,
    DateTime CreatedAt,
    AdminLocation Location,
    IReadOnlyList<AdminCurrencyLine> Currencies,
    IReadOnlyList<AdminItemLine> Items);
