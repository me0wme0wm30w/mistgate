using System.Globalization;
using System.Text.Json;
using Mistgate.Admin.Settings;
using Mistgate.Game.Settings;

namespace Mistgate.Admin.Components.Pages.Settings;

/// <summary>
/// A setting's value while the owner edits it, in the shape of its kind: text (numbers, text, choices), on / off, a list
/// of entries or a map of keys to whole numbers. <see cref="ToJson"/> turns it into the value the settings service takes.
/// </summary>
public sealed class SettingDraft
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public string Text { get; set; } = "";

    public bool Flag { get; set; }

    public List<string> Items { get; } = [];

    public List<SettingMapEntry> Entries { get; } = [];

    /// <summary>The entry being typed into the "add" box of a list.</summary>
    public string NewItem { get; set; } = "";

    /// <summary>A draft holding the setting's configured value (the stored value, else the configuration file value).</summary>
    public static SettingDraft From(AdminSettingView setting)
    {
        var value = Configured(setting);
        var draft = new SettingDraft();

        switch (value.ValueKind)
        {
            case JsonValueKind.True or JsonValueKind.False:
                draft.Flag = value.GetBoolean();
                break;
            case JsonValueKind.Array:
                draft.Items.AddRange(value.EnumerateArray().Select(item => item.ToString()));
                break;
            case JsonValueKind.Object:
                draft.Entries.AddRange(value.EnumerateObject()
                    .Select(entry => new SettingMapEntry { Key = entry.Name, Value = entry.Value.ToString() }));
                break;
            case JsonValueKind.String:
                draft.Text = value.GetString() ?? "";
                break;
            default:
                draft.Text = value.ToString();
                break;
        }

        return draft;
    }

    /// <summary>What the setting is configured to now: the operator's stored value, else the file value.</summary>
    public static JsonElement Configured(AdminSettingView setting) => setting.Override ?? setting.File;

    /// <summary>The draft differs from the configured value (or cannot be read as a value at all).</summary>
    public bool Differs(AdminSettingView setting)
    {
        var (value, _) = ToJson(setting.Kind);

        return value is not { } json || !JsonElement.DeepEquals(json, Configured(setting));
    }

    /// <summary>The draft as the JSON value of <paramref name="kind"/>, or why it cannot be one.</summary>
    public (JsonElement? Value, string? Error) ToJson(SettingKind kind) => kind switch
    {
        SettingKind.Integer => long.TryParse(Text.Trim(), NumberStyles.Integer, Culture, out var whole)
            ? (JsonSerializer.SerializeToElement(whole), null)
            : (null, "Enter a whole number."),
        SettingKind.Number => double.TryParse(Text.Trim(), NumberStyles.Float, Culture, out var number)
            ? (JsonSerializer.SerializeToElement(number), null)
            : (null, "Enter a number."),
        SettingKind.Boolean => (JsonSerializer.SerializeToElement(Flag), null),
        SettingKind.TextList => (JsonSerializer.SerializeToElement(Items.Select(item => item.Trim()).ToList()), null),
        SettingKind.IntegerMap => MapJson(),
        _ => (JsonSerializer.SerializeToElement(Text), null),
    };

    public void AddItem()
    {
        if (NewItem.Trim() is { Length: > 0 } item)
        {
            Items.Add(item);
        }

        NewItem = "";
    }

    private (JsonElement? Value, string? Error) MapJson()
    {
        var map = new Dictionary<string, long>(StringComparer.Ordinal);

        foreach (var entry in Entries.Where(entry => entry.Key.Trim().Length > 0 || entry.Value.Trim().Length > 0))
        {
            var key = entry.Key.Trim();
            if (key.Length == 0 || !long.TryParse(entry.Value.Trim(), NumberStyles.Integer, Culture, out var value))
            {
                return (null, "Every entry needs a name and a whole number.");
            }

            if (!map.TryAdd(key, value))
            {
                return (null, $"\"{key}\" appears twice.");
            }
        }

        return (JsonSerializer.SerializeToElement(map), null);
    }
}
