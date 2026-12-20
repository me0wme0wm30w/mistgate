namespace Mistgate.Admin.Components.Pages.Settings;

/// <summary>One row of a map setting being edited: its key and its whole-number value (as typed).</summary>
public sealed class SettingMapEntry
{
    public string Key { get; set; } = "";

    public string Value { get; set; } = "";
}
