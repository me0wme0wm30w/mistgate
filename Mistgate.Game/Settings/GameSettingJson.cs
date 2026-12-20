using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mistgate.Game.Settings;

/// <summary>How setting values are written as JSON (stored overrides, the admin API): enums as their names.</summary>
public static class GameSettingJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static JsonElement ToElement(object? value, Type type) => JsonSerializer.SerializeToElement(value, type, Options);

    /// <summary>The value as the setting's type, or the reason it does not fit.</summary>
    public static (object? Value, string? Error) Parse(JsonElement json, Type type)
    {
        try
        {
            var value = json.Deserialize(type, Options);

            return value is null ? (null, "a value is required") : (value, null);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException)
        {
            return (null, $"not a valid {Describe(type)}");
        }
    }

    public static bool SameValue(JsonElement first, JsonElement second) => first.GetRawText() == second.GetRawText();

    private static string Describe(Type type)
    {
        if (type == typeof(bool))
        {
            return "true / false";
        }

        if (type == typeof(List<string>))
        {
            return "list of text entries";
        }

        if (type == typeof(Dictionary<string, int>))
        {
            return "map of names to whole numbers";
        }

        return type.IsEnum ? "choice" : type.Name.ToLowerInvariant();
    }
}
