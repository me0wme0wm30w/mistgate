namespace Mistgate.Game.Gamemaster;

/// <summary>
/// The words of a GM chat line; [0] is the command, missing or unparsable arguments fall back to a default.
/// </summary>
public sealed class GamemasterArgs(string[] words)
{
    public int Count => words.Length;

    /// <summary>Word <paramref name="index"/>, or "" when missing.</summary>
    public string this[int index] => index < words.Length ? words[index] : "";

    public long Long(int index, long fallback = 0) =>
        index < words.Length && long.TryParse(words[index], out var value) ? value : fallback;

    public int Int(int index, int fallback) =>
        index < words.Length && int.TryParse(words[index], out var value) ? value : fallback;
}
