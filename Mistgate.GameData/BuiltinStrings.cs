namespace Mistgate.GameData;

/// <summary>Lookups in the STRING_BUILTIN table of the operator's game data.</summary>
public static class BuiltinStrings
{
    /// <summary>The entry whose text (its first 16 characters) keys the client→server packet cipher.</summary>
    public const int PacketKeyId = 1020018;

    /// <summary>English text of a STRING_BUILTIN entry; null when the table or the entry is missing.</summary>
    public static string? English(GameTables tables, int stringId)
    {
        var text = tables.Table("STRING_BUILTIN").Find("StringId", stringId)?["ENG"];

        return string.IsNullOrEmpty(text) ? null : text;
    }
}
