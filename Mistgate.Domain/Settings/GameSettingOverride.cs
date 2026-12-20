namespace Mistgate.Domain.Settings;

/// <summary>
/// An operator's value for one run-time setting (Game.Settings.GameSettingCatalog), laid over the configuration files:
/// the setting key, the value as JSON, when and by whom it was last set.
/// </summary>
public sealed class GameSettingOverride
{
    public string Key { get; set; } = "";

    public string Value { get; set; } = "";

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string UpdatedBy { get; set; } = "";
}
