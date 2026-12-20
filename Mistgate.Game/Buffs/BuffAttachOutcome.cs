namespace Mistgate.Game.Buffs;

/// <summary>What an attach did. Only the applied outcomes send GAME_CLIENT_ATTACH_BUFF.</summary>
public enum BuffAttachOutcome
{
    /// <summary>
    /// Not attached: unknown buff, probability roll, immunity / blocking state (4002, 4003, 4032, 4036, 4043).
    /// </summary>
    Refused,

    /// <summary>
    /// Already active and nothing changes: UpdateRule 1, or an infinite buff at max stacks / at the same level. No packet.
    /// </summary>
    Ignored,

    /// <summary>A new buff (stack 1).</summary>
    Attached,

    /// <summary>The timer was reset to the full duration; level and stacks unchanged.</summary>
    Refreshed,

    /// <summary>One more stack (BuffOverlap), the level taken from the new application and the timer reset.</summary>
    Stacked,

    /// <summary>A non-stacking buff at another level: the old one was detached and a fresh one attached.</summary>
    Replaced,
}
