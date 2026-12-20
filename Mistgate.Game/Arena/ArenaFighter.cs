namespace Mistgate.Game.Arena;

/// <summary>
/// A member of an Arena match: its team (1 or 2), the enemies it defeated over the match, whether it fell in the
/// current round (it stays down until the next round) and whether it left the match for good.
/// </summary>
public sealed class ArenaFighter
{
    public required long CharacterId { get; init; }

    public required int Team { get; init; }

    public string Name { get; init; } = "";

    public int ClassId { get; init; }

    public int Level { get; init; }

    public int Kills { get; set; }

    /// <summary>Fell in the current round.</summary>
    public bool Down { get; set; }

    /// <summary>Left the match (its instance) before the end.</summary>
    public bool Left { get; set; }
}
