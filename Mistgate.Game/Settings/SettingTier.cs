namespace Mistgate.Game.Settings;

/// <summary>Who an operator setting is for.</summary>
public enum SettingTier
{
    /// <summary>Gameplay tuning; the default is the official behaviour.</summary>
    Game,

    /// <summary>Test and debugging switches (Mistgate:Developer); off by default, not official behaviour.</summary>
    Developer,
}
