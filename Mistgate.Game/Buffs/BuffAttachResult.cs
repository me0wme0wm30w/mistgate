namespace Mistgate.Game.Buffs;

/// <summary>
/// Result of an attach: the outcome and the active buff (null when refused; the untouched buff when ignored).
/// </summary>
public sealed record BuffAttachResult(BuffAttachOutcome Outcome, ActiveBuff? Buff)
{
    public static BuffAttachResult Refused { get; } = new(BuffAttachOutcome.Refused, null);

    /// <summary>The buff was attached or changed (an attach packet went out).</summary>
    public bool Applied => Outcome is not (BuffAttachOutcome.Refused or BuffAttachOutcome.Ignored);

    /// <summary>A new buff or one more stack: effects (re)applied, detachBuffID / states / BUFF_OVERLAPCALL run.</summary>
    public bool Grew => Outcome is BuffAttachOutcome.Attached or BuffAttachOutcome.Stacked or BuffAttachOutcome.Replaced;
}
