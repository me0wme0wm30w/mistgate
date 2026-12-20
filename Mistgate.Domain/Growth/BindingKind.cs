namespace Mistgate.Domain.Growth;

/// <summary>
/// What a <see cref="CharacterSlotBinding"/> row binds. Owner = deck / pet / item, Slot = position, Value = bound
/// thing.
/// </summary>
public enum BindingKind
{
    /// <summary>Owner = deck index, Slot = equip slot, Value = item uid.</summary>
    MagicStoneDeck = 1,

    MysticalPieceDeck = 2,
    MagicOrbDeck = 3,

    /// <summary>Owner = deck index, Slot = 0, Value = symbol id.</summary>
    SymbolDeck = 4,

    /// <summary>Owner = deck id, Slot = slot id, Value = pet tid.</summary>
    PetDeck = 5,

    /// <summary>Owner = pet tid, Slot = slot id, Value = item uid.</summary>
    PetEquip = 6,

    /// <summary>Owner = vehicle group, Slot = position, Value = item uid.</summary>
    VehicleItem = 7,

    /// <summary>Owner = item uid, Slot = jewel slot, Value = jewel item index.</summary>
    Jewel = 8,

    /// <summary>Owner = 0, Slot = costume parts, Value = costume id.</summary>
    Costume = 9,

    /// <summary>Owner = 0, Slot = costume parts, Value = 1 hidden.</summary>
    CostumeHide = 10,

    /// <summary>Owner = 0, Slot = luxury parts, Value = item uid.</summary>
    LuxuryCostume = 11,

    /// <summary>Owner = 0, Slot = luxury parts, Value = 1 hidden.</summary>
    LuxuryHide = 12,

    /// <summary>Owner = 0, Slot = magic stone equip slot, Value = item uid (legacy single deck).</summary>
    MagicStone = 13,
}
