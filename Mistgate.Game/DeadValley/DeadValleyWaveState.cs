namespace Mistgate.Game.DeadValley;

/// <summary>
/// What the appearance schedule of a valley zone has done so far: the battle it follows, that battle's time left at its
/// last check (the moments at or above it are past), the minimap icons shown (row ids, in the order they came), the wave
/// bosses of each moment whose icon is still shown (monster uids by row id) and the Cintamani Stone standing on each
/// stone spot (by spot index: the monster uid and since when it is gone, if it is). Callers lock the state around
/// changes.
/// </summary>
public sealed class DeadValleyWaveState(long lastRemaining)
{
    public DeadValleyBattle? Battle { get; private set; }

    public long LastRemaining { get; set; } = lastRemaining;

    public List<int> Icons { get; } = new();

    public Dictionary<int, List<ulong>> Bosses { get; } = new();

    public Dictionary<int, (ulong Uid, DateTime? GoneSince)> Stones { get; } = new();

    /// <summary>
    /// Follow <paramref name="battle"/> from <paramref name="lastRemaining"/>: a new battle of the zone starts its moments
    /// and icons over (the caller has dismissed the last battle's bosses).
    /// </summary>
    public void Follow(DeadValleyBattle battle, long lastRemaining)
    {
        Battle = battle;
        LastRemaining = lastRemaining;
        Icons.Clear();
        Bosses.Clear();
    }
}
