namespace Mistgate.Domain.Characters;

/// <summary>
/// One customize_info {type, value} a character chose for one of its classes (the origin class or an unlocked phase
/// class). The active class's look is <see cref="Character.Customization"/>; the other classes keep theirs here.
/// </summary>
public sealed class ClassCustomizeEntry
{
    public long Id { get; set; }
    public long CharacterId { get; set; }
    public int ClassId { get; set; }
    public int Type { get; set; }
    public int Value { get; set; }
}
