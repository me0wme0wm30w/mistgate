namespace Mistgate.Game.Items.Sublimation;

/// <summary>
/// What one material slot of an Altar of Sublimation recipe accepts (ITEM_LOFTY_MATERIAL MaterialGrade/Tier/MainType/
/// SubType of the slot): an item of this grade, tier and main type whose sub type is one of <see cref="SubTypes"/>.
/// </summary>
public sealed record SublimationSlot(int Grade, int Tier, int MainType, IReadOnlyList<int> SubTypes);
