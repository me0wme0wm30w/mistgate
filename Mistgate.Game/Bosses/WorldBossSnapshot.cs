namespace Mistgate.Game.Bosses;

/// <summary>
/// The boss clock as saved: the appearances already handled per schedule and zone (the boss was killed, left or its
/// spawn chance failed) and the bosses still alive.
/// </summary>
public sealed record WorldBossSnapshot(
    List<(int TimelineId, long ZoneUid, DateTime Start)> Handled,
    List<SavedWorldBoss> Alive);
