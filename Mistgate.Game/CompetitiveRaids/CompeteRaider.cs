namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// A player of a Competitive Raid: its team (1 = A, 2 = B), the enemies it defeated, its damage to the boss, what the
/// raid gave it and whether it left before the end.
/// </summary>
public sealed class CompeteRaider
{
    public required long CharacterId { get; init; }

    public required int Team { get; init; }

    public string Name { get; init; } = "";

    public int ClassId { get; init; }

    public int Level { get; init; }

    public int PvpKills { get; set; }

    public long BossDamage { get; set; }

    public bool Left { get; set; }

    /// <summary>The raid's rewards reached it (it was inside at the result).</summary>
    public bool Rewarded { get; set; }

    /// <summary>Items its result drop rolls gave it.</summary>
    public List<(int ItemId, int Count)> Drops { get; set; } = [];
}
