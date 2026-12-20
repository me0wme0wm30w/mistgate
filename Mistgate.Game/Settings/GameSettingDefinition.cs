namespace Mistgate.Game.Settings;

/// <summary>
/// One operator setting the admin panel edits at run time. <see cref="Key"/> is the property path in ServerConfig
/// ("PkAggressorSeconds", "Developer.GamemasterCommands"); the configuration key is the same path under Mistgate with ':'
/// separators. <see cref="Rule"/> checks a parsed value beyond its type and range (null = valid, else the reason).
/// </summary>
public sealed record GameSettingDefinition(
    string Key,
    string Group,
    string Label,
    string Description,
    SettingKind Kind)
{
    public SettingApply Apply { get; init; } = SettingApply.Live;

    public SettingTier Tier { get; init; } = SettingTier.Game;

    public double? Min { get; init; }

    public double? Max { get; init; }

    /// <summary>Unit shown next to the value ("%", "seconds", "cm"...); empty = none.</summary>
    public string Unit { get; init; } = "";

    /// <summary>The values a <see cref="SettingKind.Choice"/> accepts.</summary>
    public IReadOnlyList<string> AllowedValues { get; init; } = [];

    /// <summary>
    /// How the default relates to the official game: "official" when it is the official value or comes from the game
    /// tables, otherwise why the best-known value is kept.
    /// </summary>
    public string Official { get; init; } = "official";

    /// <summary>Extra check of a parsed value: null = valid, else why it is refused.</summary>
    public Func<object, string?>? Rule { get; init; }

    /// <summary>The configuration key of the setting (appsettings / environment: Mistgate:Developer:GamemasterCommands).</summary>
    public string ConfigKey => "Mistgate:" + Key.Replace('.', ':');
}
