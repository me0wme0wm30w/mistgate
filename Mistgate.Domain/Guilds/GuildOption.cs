namespace Mistgate.Domain.Guilds;

/// <summary>Guild setting (_guild_option {option_type, option_value}).</summary>
public sealed class GuildOption
{
    public long GuildId { get; set; }
    public int OptionType { get; set; }
    public int Value { get; set; }
}
