using System.Text.Json;
using System.Text.Json.Serialization;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Patches.Serialization;

/// <summary>Reads "PatchInfos", an object mixing step arrays with the "TargetPlatform" string, into <see cref="PatchInfoSteps"/>.</summary>
public sealed class PatchInfoStepsConverter : JsonConverter<PatchInfoSteps>
{
    private const string TargetPlatform = "TargetPlatform";

    public override PatchInfoSteps Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("PatchInfos is not an object");
        }

        var steps = new Dictionary<string, IReadOnlyList<PatchFile>>();
        var platform = "";

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString()!;
            reader.Read();

            if (reader.TokenType == JsonTokenType.StartArray)
            {
                steps[name] = JsonSerializer.Deserialize(ref reader, UpdaterJson.Default.IReadOnlyListPatchFile) ?? [];
            }
            else if (name == TargetPlatform && reader.TokenType == JsonTokenType.String)
            {
                platform = reader.GetString()!;
            }
            else
            {
                reader.Skip();
            }
        }

        return new PatchInfoSteps(steps, platform);
    }

    public override void Write(Utf8JsonWriter writer, PatchInfoSteps value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        foreach (var (name, files) in value.Steps)
        {
            writer.WritePropertyName(name);
            JsonSerializer.Serialize(writer, files, UpdaterJson.Default.IReadOnlyListPatchFile);
        }

        writer.WriteString(TargetPlatform, value.TargetPlatform);
        writer.WriteEndObject();
    }
}
