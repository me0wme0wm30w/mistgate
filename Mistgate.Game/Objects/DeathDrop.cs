namespace Mistgate.Game.Objects;

/// <summary>
/// What a death left on the ground (a PK_STEAL drop object): the goods (money id or item index, count), the character
/// that owns them (the killer of a player kill, else the victim), until when only the owner may pick them up, and when
/// the object disappears.
/// </summary>
public sealed record DeathDrop(
    long OwnerId,
    DateTime ProtectedUntil,
    DateTime ExpiresAt,
    IReadOnlyList<(int Id, long Count)> Goods);
