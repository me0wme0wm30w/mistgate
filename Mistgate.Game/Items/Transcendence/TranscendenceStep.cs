namespace Mistgate.Game.Items.Transcendence;

/// <summary>
/// One special enhancement step of a trance group (an ITEM_TRANSCENDENCE_DEFINE row): reaching <see cref="Step"/> costs
/// <see cref="Costs"/> and <see cref="RequiredCount"/> of the special enhancement stone <see cref="RequiredUseId"/>;
/// <see cref="BoosterCount"/> of the optional item <see cref="BoosterUseId"/> adds <see cref="BoosterRate"/> to the
/// success rate. Rates are out of 100000: <see cref="SuccessRate"/> succeeds, the next <see cref="DestroyRate"/> is a
/// great failure (the item is destroyed and <see cref="FailRewards"/> are rolled), the rest a plain failure.
/// <see cref="EffectValue"/> is the stat increase of the step over the item's base value, in 1/10000 (the stat tables
/// carry the resulting values).
/// </summary>
public sealed record TranscendenceStep(
    int Group,
    int Step,
    int EffectValue,
    IReadOnlyList<(int Type, long Amount)> Costs,
    int RequiredUseId,
    int RequiredCount,
    int BoosterUseId,
    int BoosterCount,
    int BoosterRate,
    int SuccessRate,
    int DestroyRate,
    IReadOnlyList<TranscendenceFailReward> FailRewards);
