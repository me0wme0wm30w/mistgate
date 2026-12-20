namespace Mistgate.Game.Items.Transcendence;

/// <summary>
/// How a special enhancement attempt ended (trance_result). A failure keeps the item, a great failure destroys it;
/// the wire values follow that order (inferred).
/// </summary>
public enum TranscendenceResult
{
    Failure = 0,
    Success = 1,
    GreatFailure = 2,
}
