namespace Mistgate.Domain.Guilds;

/// <summary>Saved translation of a guild text (PR / notice) per language.</summary>
public sealed class GuildTranslation
{
    public long GuildId { get; set; }
    public int ContentsIndex { get; set; }
    public int LanguageIdx { get; set; }
    public string Text { get; set; } = "";
}
