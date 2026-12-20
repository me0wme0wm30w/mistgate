namespace Mistgate.Game.DeadValley;

/// <summary>A living Dead Valley boss as saved: the moment (row id) it came with, the monster, its marker and its health.</summary>
public sealed record SavedDeadValleyBoss(int RowId, int MonsterId, float X, float Y, float Z, int Hp);
