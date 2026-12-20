namespace Mistgate.Game.GuildWars;

/// <summary>
/// The guild war state that outlives a restart: operator overrides of the calendar (every forced phase), cycles called
/// off per site and the standing of every running battle.
/// </summary>
public sealed record GuildWarSnapshot(
    List<GuildWarSegment> Overrides,
    List<(GuildWarKind Kind, int SiteId, long Cycle)> Cancelled,
    List<GuildWarBattleScores> Battles);
