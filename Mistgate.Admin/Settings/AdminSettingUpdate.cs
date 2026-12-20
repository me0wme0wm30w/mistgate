using System.Text.Json;

namespace Mistgate.Admin.Settings;

/// <summary>New value of a setting, in the JSON shape of its kind (number, true/false, text, list, map, choice name).</summary>
public sealed record AdminSettingUpdate(JsonElement Value);
