namespace Mistgate.Game.PlayerKill;

/// <summary>Saved death drop objects and the non-owner pickup counts (character, window start, pickups).</summary>
public sealed record DeathDropSnapshot(
    List<SavedDeathDrop> Drops,
    List<(long CharacterId, DateTime Since, int Count)> Pickups);
