namespace Mistgate.Updater.Policy.Enums;

/// <summary>What the boot run does with the live release.</summary>
public enum UpdateDecision
{
    /// <summary>The installed data is what the live game serves.</summary>
    UpToDate,

    /// <summary>Install the live release (same client version, or a new one whose protocol is verified unchanged).</summary>
    Apply,

    /// <summary>Keep serving the installed data (a new client that could not be verified, or a live client older than installed).</summary>
    Keep,
}
