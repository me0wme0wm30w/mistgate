namespace Mistgate.Game.Settings;

/// <summary>When a changed operator setting takes effect.</summary>
public enum SettingApply
{
    /// <summary>Immediately, on every node.</summary>
    Live,

    /// <summary>At the next server start (the value is stored now).</summary>
    Restart,
}
