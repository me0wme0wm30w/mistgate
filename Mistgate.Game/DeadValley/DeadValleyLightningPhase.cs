namespace Mistgate.Game.DeadValley;

/// <summary>
/// One phase of the Great Lightning Circle: when it comes (seconds of battle time left), the helper monster that
/// announces it (0 = none) with the buff it wears down its own health with each second (so it lives
/// <paramref name="WarningSeconds"/>), and the circles that strike once the helper is gone.
/// </summary>
public sealed record DeadValleyLightningPhase(
    int RemainingSeconds,
    int HelperMonsterId,
    int HelperBuffId,
    int WarningSeconds,
    IReadOnlyList<DeadValleyLightningStriker> Strikers);
