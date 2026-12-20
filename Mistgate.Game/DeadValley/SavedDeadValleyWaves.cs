namespace Mistgate.Game.DeadValley;

/// <summary>
/// The appearance schedule of one Dead Valley battle as saved: its valley zone and when its battle time is over (which
/// battle it is), the battle time left at the last check, the minimap icons shown and the bosses still alive.
/// </summary>
public sealed record SavedDeadValleyWaves(
    long ZoneUid,
    long EndsAt,
    long LastRemaining,
    List<int> Icons,
    List<SavedDeadValleyBoss> Bosses);
