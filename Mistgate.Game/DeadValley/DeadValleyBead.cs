namespace Mistgate.Game.DeadValley;

/// <summary>A Dead Valley stat bead: its OBJECT id, the stat buff it raises (OBJECT.BuffId) and by how many levels (BuffOverLap).</summary>
public sealed record DeadValleyBead(int ObjectId, int BuffId, int Levels);
