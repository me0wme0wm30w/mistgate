using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mistgate.Updater.Live.Models;

/// <summary>
/// One client version's entry in the bootstrap document: where that version runs its version check. The field
/// names carry a service prefix, so the URL is the one field whose name ends in "ServiceUrl".
/// </summary>
public sealed class EnvVersionSetting
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement> Fields { get; set; } = [];

    [JsonIgnore]
    public string? ServiceUrl => Fields
        .Where(entry => entry.Key.EndsWith("ServiceUrl", StringComparison.Ordinal) && entry.Value.ValueKind == JsonValueKind.String)
        .Select(entry => entry.Value.GetString())
        .FirstOrDefault();
}
