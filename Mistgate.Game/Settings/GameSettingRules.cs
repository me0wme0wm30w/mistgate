using System.Text.RegularExpressions;
using Mistgate.Game.GuildWars;
using Mistgate.Game.WorldServers;

namespace Mistgate.Game.Settings;

/// <summary>Format checks of the text-shaped operator settings (null = valid, else why the value is refused).</summary>
public static partial class GameSettingRules
{
    private static readonly GuildWarKind[] SealableKinds =
        [GuildWarKind.StrongPoint, GuildWarKind.DarkAltar, GuildWarKind.Plunder];

    /// <summary>Domination rounds: "HH:mm-HH:mm" entries.</summary>
    public static string? ConquerRounds(object value) =>
        EachEntry(value, TravelSchedule.IsRound, "is not a round \"HH:mm-HH:mm\"");

    /// <summary>Sealed war sites: "Kind:siteId" with Kind StrongPoint, DarkAltar or Plunder.</summary>
    public static string? SealedSites(object value) => EachEntry(value, IsSealableSite, "is not \"Kind:siteId\" "
        + "(Kind = StrongPoint, DarkAltar or Plunder)");

    /// <summary>Content locks: "contentsType[:contentsValue]" whole numbers.</summary>
    public static string? ContentLocks(object value) =>
        EachEntry(value, entry => ContentLockPattern().IsMatch(entry), "is not \"contentsType:contentsValue\"");

    /// <summary>Forced guild war entries: "Kind[:site[:round[:battleMinutes[:readyMinutes]]]]".</summary>
    public static string? ForceStarts(object value) =>
        EachEntry(value, IsForceStart, "is not \"Kind[:site[:round[:battleMinutes[:readyMinutes]]]]\"");

    /// <summary>A stage position "(X=..,Y=..,Z=..)".</summary>
    public static string? Location(object value) =>
        value is string text && LocationPattern().IsMatch(text) ? null : "must look like (X=0,Y=0,Z=0)";

    /// <summary>Combat constant overrides: non-empty column names.</summary>
    public static string? ColumnNames(object value) =>
        value is Dictionary<string, int> map && map.Keys.All(key => !string.IsNullOrWhiteSpace(key))
            ? null
            : "column names must not be empty";

    /// <summary>Weights by MONSTER id: positive whole-number ids, weights of 0 or more.</summary>
    public static string? MonsterIds(object value) =>
        value is Dictionary<string, int> map
            && map.All(entry => int.TryParse(entry.Key, out var id) && id > 0 && entry.Value >= 0)
            ? null
            : "keys must be MONSTER ids and weights 0 or more";

    private static bool IsSealableSite(string entry)
    {
        var parts = entry.Split(':', StringSplitOptions.TrimEntries);

        return parts.Length == 2
            && Enum.TryParse<GuildWarKind>(parts[0], true, out var kind)
            && SealableKinds.Contains(kind)
            && int.TryParse(parts[1], out _);
    }

    private static bool IsForceStart(string entry)
    {
        var parts = entry.Split(':', StringSplitOptions.TrimEntries);

        return parts.Length <= 5
            && Enum.TryParse<GuildWarKind>(parts[0], true, out _)
            && parts.Skip(1).All(part => int.TryParse(part, out var number) && number >= 0);
    }

    private static string? EachEntry(object value, Func<string, bool> valid, string problem)
    {
        if (value is not List<string> entries)
        {
            return "must be a list of text entries";
        }

        var bad = entries.FirstOrDefault(entry => !valid(entry));

        return bad is null ? null : $"\"{bad}\" {problem}";
    }

    [GeneratedRegex(@"^\d+(:\d+)?$")]
    private static partial Regex ContentLockPattern();

    [GeneratedRegex(@"^\(\s*X\s*=\s*-?\d+(\.\d+)?\s*,\s*Y\s*=\s*-?\d+(\.\d+)?\s*,\s*Z\s*=\s*-?\d+(\.\d+)?\s*\)$")]
    private static partial Regex LocationPattern();
}
