namespace Mistgate.Domain.Characters;

/// <summary>customize_info {type, value} from character creation.</summary>
public sealed class CustomizeEntry
{
    public int Type { get; set; }
    public int Value { get; set; }
}
