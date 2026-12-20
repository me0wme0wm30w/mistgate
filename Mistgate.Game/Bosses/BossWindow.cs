namespace Mistgate.Game.Bosses;

/// <summary>
/// State of one boss schedule as a player sees it: running while its boss is up, with the seconds until it leaves (0 =
/// it stays until killed); otherwise the seconds until its next appearance.
/// </summary>
public sealed record BossWindow(BossSchedule Schedule, bool Running, long Remaining);
