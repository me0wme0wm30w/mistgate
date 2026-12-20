using System.Text.Json;
using Mistgate.Game.Settings;

namespace Mistgate.Admin.Settings;

/// <summary>
/// A run-time setting as the admin panel shows it: its metadata and values. <see cref="Default"/> is the official
/// default, <see cref="File"/> what the configuration files / environment set at boot, <see cref="Override"/> the
/// operator's stored value (null = none), <see cref="Effective"/> the value in force; <see cref="RestartPending"/> means
/// a stored change of a restart-only setting waits for the next start.
/// </summary>
public sealed record AdminSettingView(
    string Key,
    string ConfigKey,
    string Group,
    string Label,
    string Description,
    SettingKind Kind,
    SettingTier Tier,
    SettingApply Apply,
    double? Min,
    double? Max,
    string Unit,
    IReadOnlyList<string> AllowedValues,
    string Official,
    JsonElement Default,
    JsonElement File,
    JsonElement? Override,
    JsonElement Effective,
    bool RestartPending)
{
    public static AdminSettingView From(GameSettingState state)
    {
        var definition = state.Definition;

        return new AdminSettingView(
            definition.Key,
            definition.ConfigKey,
            definition.Group,
            definition.Label,
            definition.Description,
            definition.Kind,
            definition.Tier,
            definition.Apply,
            definition.Min,
            definition.Max,
            definition.Unit,
            definition.AllowedValues,
            definition.Official,
            state.Default,
            state.File,
            state.Override,
            state.Effective,
            state.RestartPending);
    }
}
