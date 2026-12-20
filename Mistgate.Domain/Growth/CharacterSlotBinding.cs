namespace Mistgate.Domain.Growth;

/// <summary>
/// Something placed into a slot: an item in a deck, a pet in a pet deck, a jewel in an item, a costume on a body part.
/// One row per (character, kind, owner, slot).
/// </summary>
public sealed class CharacterSlotBinding
{
    public long CharacterId { get; set; }
    public BindingKind Kind { get; set; }
    public long Owner { get; set; }
    public int Slot { get; set; }
    public long Value { get; set; }
}
