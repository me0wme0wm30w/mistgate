namespace Mistgate.Domain.Characters;

/// <summary>Client game option (_game_option_info {option_type, value}).</summary>
public sealed class GameOption
{
    public long CharacterId { get; set; }
    public int OptionType { get; set; }
    public int Value { get; set; }
}
