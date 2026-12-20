namespace Mistgate.Config;

/// <summary>
/// Where a BuffTimeAlignType 1 buff's end snaps to (ServerConfig.BuffAlignRounding, config key Mistgate:BuffAlignRounding).
/// </summary>
public enum BuffAlignRounding
{
    /// <summary>The daily reset on or before the nominal end (BuffTime after the attach).</summary>
    Before,

    /// <summary>The daily reset on or after the nominal end.</summary>
    After,
}
