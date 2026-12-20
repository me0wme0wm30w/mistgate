using Mistgate.Domain.Items;

namespace Mistgate.Game.Items.Transcendence;

/// <summary>
/// What one special enhancement request did: <see cref="Result"/> is 0 or the error code, <see cref="Roll"/> how the
/// attempt ended, <see cref="Item"/> the enhanced item (null once destroyed), <see cref="DestroyedUid"/> the uid of a
/// destroyed item and <see cref="Pieces"/> the items its great failure left behind.
/// </summary>
public sealed record TranscendenceOutcome(
    int Result,
    TranscendenceResult Roll = TranscendenceResult.Failure,
    InventoryItem? Item = null,
    long DestroyedUid = 0,
    IReadOnlyList<InventoryItem>? Pieces = null);
