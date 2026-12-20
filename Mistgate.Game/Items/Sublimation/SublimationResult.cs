namespace Mistgate.Game.Items.Sublimation;

/// <summary>
/// How an Altar of Sublimation attempt ended (GAME_CLIENT_MAKE_LOFTY.lofty_result). The altar names three outcomes:
/// failure, success and great success; their wire values follow that order (inferred).
/// </summary>
public enum SublimationResult
{
    Failure = 0,
    Success = 1,
    GreatSuccess = 2,
}
