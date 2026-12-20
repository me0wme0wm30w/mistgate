using System.Text.Json;

namespace Mistgate.Game.Settings;

/// <summary>Checks a proposed value of a setting: its type, range, allowed values and format rule.</summary>
public static class GameSettingValidator
{
    /// <summary>The parsed value, or the reason it is refused.</summary>
    public static (object? Value, string? Error) Check(GameSettingDefinition definition, JsonElement json)
    {
        var (value, error) = GameSettingJson.Parse(json, GameSettingAccessor.TypeOf(definition.Key));
        if (value is null)
        {
            return (null, error);
        }

        error = definition.Kind switch
        {
            SettingKind.Integer or SettingKind.Number => CheckRange(definition, Convert.ToDouble(value)),
            SettingKind.Choice => CheckChoice(definition, json),
            _ => null,
        };

        error ??= definition.Rule?.Invoke(value);

        return error is null ? (value, null) : (null, error);
    }

    private static string? CheckRange(GameSettingDefinition definition, double number)
    {
        if (definition.Min is { } min && number < min)
        {
            return $"must be at least {min}";
        }

        if (definition.Max is { } max && number > max)
        {
            return $"must be at most {max}";
        }

        return null;
    }

    private static string? CheckChoice(GameSettingDefinition definition, JsonElement json)
    {
        var name = json.ValueKind == JsonValueKind.String ? json.GetString() : null;

        return definition.AllowedValues.Contains(name, StringComparer.OrdinalIgnoreCase)
            ? null
            : $"must be one of {string.Join(", ", definition.AllowedValues)}";
    }
}
