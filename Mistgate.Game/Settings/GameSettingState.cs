using System.Text.Json;

namespace Mistgate.Game.Settings;

/// <summary>
/// A setting and its values: <see cref="Default"/> the official default, <see cref="File"/> the value of the
/// configuration files / environment at boot, <see cref="Override"/> the operator's stored value (null = none) and
/// <see cref="Effective"/> the value in force. <see cref="RestartPending"/>: a stored change waits for the next start.
/// </summary>
public sealed record GameSettingState(
    GameSettingDefinition Definition,
    JsonElement Default,
    JsonElement File,
    JsonElement? Override,
    JsonElement Effective)
{
    public bool RestartPending => !GameSettingJson.SameValue(Effective, Override ?? File);
}
