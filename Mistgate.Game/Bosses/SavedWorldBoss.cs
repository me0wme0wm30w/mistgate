using Mistgate.Game.Runtime;

namespace Mistgate.Game.Bosses;

/// <summary>A scheduled boss alive when the state was saved: its schedule, zone, appearance (start) and fight.</summary>
public sealed record SavedWorldBoss(int TimelineId, long ZoneUid, DateTime Start, MonsterProgress Progress);
