namespace Mistgate.Game.Settings;

/// <summary>Value type of an operator setting, as the admin panel edits it.</summary>
public enum SettingKind
{
    /// <summary>Whole number (Min / Max apply).</summary>
    Integer,

    /// <summary>Decimal number (Min / Max apply).</summary>
    Number,

    /// <summary>On / off.</summary>
    Boolean,

    /// <summary>Free text.</summary>
    Text,

    /// <summary>One of <see cref="GameSettingDefinition.AllowedValues"/>.</summary>
    Choice,

    /// <summary>List of text entries.</summary>
    TextList,

    /// <summary>Map of text keys to whole numbers.</summary>
    IntegerMap,
}
