namespace Mistgate.Game.Bosses;

/// <summary>One character's damage on a world / event boss, with what the ranking shows of it.</summary>
public sealed record BossContributor(long CharacterId, string Name, int ClassId, int Level, long Damage);
