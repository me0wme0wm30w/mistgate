using System.Text.RegularExpressions;

namespace Mistgate.Updater.Paks;

/// <summary>
/// What a content pak can hold and in which order paks apply, from the pak file name "&lt;scope&gt;_&lt;part&gt;_&lt;timestamp&gt;": a dotted scope names the content folder or asset
/// the pak holds, a bare scope holds anything. Names outside the convention may hold anything. The scope only narrows which indexes are read; the index itself is the authority.
/// </summary>
public static partial class PakScope
{
    private const string DirectoryKind = "Dir";
    private const string AssetKind = "Skeleton";

    /// <summary>Content path prefix a pak is limited to; null = not limited.</summary>
    public static string? Root(string fileName)
    {
        var match = PatchName().Match(fileName);
        if (!match.Success)
        {
            return null;
        }

        var scope = match.Groups["scope"].Value;

        if (scope == DirectoryKind)
        {
            return "/game/";
        }

        if (scope.StartsWith(DirectoryKind + ".", StringComparison.Ordinal))
        {
            return "/game/" + AsPath(scope[(DirectoryKind.Length + 1)..]) + "/";
        }

        if (scope.StartsWith(AssetKind + ".", StringComparison.Ordinal))
        {
            return "/game/" + AsPath(scope[(AssetKind.Length + 1)..]);
        }

        return null;
    }

    public static bool MayContain(string fileName, string key)
    {
        return Root(fileName) is not { } root || key.StartsWith(root, StringComparison.Ordinal);
    }

    /// <summary>Patch order: paks with a timestamp after those without, then by timestamp, then by name. The last one wins.</summary>
    public static int Compare(string a, string b)
    {
        var stampA = Stamp(a);
        var stampB = Stamp(b);

        if ((stampA is null) != (stampB is null))
        {
            return stampA is null ? -1 : 1;
        }

        var byStamp = string.CompareOrdinal(stampA, stampB);

        return byStamp != 0 ? byStamp : string.CompareOrdinal(a, b);
    }

    private static string? Stamp(string fileName)
    {
        var match = PatchName().Match(fileName);

        return match.Success ? match.Groups["stamp"].Value : null;
    }

    private static string AsPath(string dotted) => dotted.Replace('.', '/').ToLowerInvariant();

    [GeneratedRegex(@"^(?<scope>.+)_\d+_(?<stamp>\d{12})\.pak$")]
    private static partial Regex PatchName();
}
