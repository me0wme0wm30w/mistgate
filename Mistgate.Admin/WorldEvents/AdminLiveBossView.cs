namespace Mistgate.Admin.WorldEvents;

/// <summary>A placed world boss: its zone and world, monster uid, health and when it leaves (null = when killed).</summary>
public sealed record AdminLiveBossView(long ZoneUid, int WorldId, ulong MonsterUid, int Hp, int MaxHp, DateTime? LeavesAt);
