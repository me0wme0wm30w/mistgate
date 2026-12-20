using Mistgate.Game.Combat.Spawning;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// One timed moment of a Dead Valley battle (a DEAD_VALLEY_PROGRESS row): when it comes (seconds of battle time left),
/// its minimap icon (the row id; <paramref name="IconId"/> is the kind of icon), the notice shown to the battle (0 = none)
/// and the bosses that appear with it.
/// </summary>
public sealed record DeadValleyWave(int RowId, int IconId, int RemainingSeconds, int MessageId, IReadOnlyList<MonsterSpawnPoint> Bosses);
