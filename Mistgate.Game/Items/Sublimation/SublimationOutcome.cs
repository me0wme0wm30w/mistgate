using Mistgate.Domain.Items;

namespace Mistgate.Game.Items.Sublimation;

/// <summary>
/// What one Altar of Sublimation request did: <see cref="Result"/> is 0 or the error code, <see cref="Roll"/> how the
/// attempt ended and <see cref="Item"/> the item the player holds afterwards (the reward on a success, the returned
/// center material on a failure). Read the item's uid once the attempt is saved.
/// </summary>
public sealed record SublimationOutcome(
    int Result,
    SublimationResult Roll = SublimationResult.Failure,
    InventoryItem? Item = null);
