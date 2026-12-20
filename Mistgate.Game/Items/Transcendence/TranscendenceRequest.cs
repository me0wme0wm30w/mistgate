namespace Mistgate.Game.Items.Transcendence;

/// <summary>
/// A special enhancement request: the kind of item and the item, the special enhancement stone stack the client chose
/// (0 = any) and whether the success booster is used. Spirit gear also names the spirit and slot wearing it (spirit 0 =
/// the treasure is in the bag).
/// </summary>
public sealed record TranscendenceRequest(
    TranscendenceTarget Target,
    ulong ItemUid,
    ulong MaterialUid,
    bool UseBooster,
    int PetTid = 0,
    int SlotId = 0);
