namespace Mistgate.Game.Settings;

/// <summary>
/// Outcome of a settings write: the state before and after, or why it was refused (<see cref="Error"/>;
/// <see cref="UnknownKey"/> when no such setting exists).
/// </summary>
public sealed record GameSettingChange(string Key, GameSettingState? Before, GameSettingState? After, string? Error)
{
    public bool UnknownKey { get; init; }

    public bool Succeeded => Error is null;

    public static GameSettingChange Done(GameSettingState before, GameSettingState after) =>
        new(after.Definition.Key, before, after, null);

    public static GameSettingChange Refused(string key, string error) => new(key, null, null, error);

    public static GameSettingChange Unknown(string key) =>
        new(key, null, null, $"unknown setting {key}") { UnknownKey = true };
}
