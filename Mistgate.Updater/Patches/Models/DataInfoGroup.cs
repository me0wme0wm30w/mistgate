using System.Text.Json.Serialization;

namespace Mistgate.Updater.Patches.Models;

/// <summary>One folder of the table manifest ("" = the root): csv file name -> md5 (hex).</summary>
public sealed record DataInfoGroup(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("files")] IReadOnlyDictionary<string, string> Files);
