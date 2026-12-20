namespace Mistgate.Game.GuildWars;

/// <summary>A scheduled war site: a war kind and its table id (tournament 1, sabuk 1, siege 10101, strong point 101...).</summary>
public sealed record GuildWarSite(GuildWarKind Kind, int SiteId);
