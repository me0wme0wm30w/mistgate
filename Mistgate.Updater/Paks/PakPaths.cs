namespace Mistgate.Updater.Paks;

/// <summary>
/// Normalized pak paths: lower case, forward slashes, and the project's Content folder mapped to "/game/" (the form the data
/// tables use, e.g. STAGE.GraphicLevel "/Game/Maps/...").
/// </summary>
public static class PakPaths
{
    private const string ContentFolder = "/content/";

    public static string Normalize(string path)
    {
        var key = "/" + path.Replace('\\', '/').ToLowerInvariant();

        while (key.Contains("//", StringComparison.Ordinal))
        {
            key = key.Replace("//", "/", StringComparison.Ordinal);
        }

        var content = key.IndexOf(ContentFolder, StringComparison.Ordinal);
        if (content >= 0)
        {
            key = "/game/" + key[(content + ContentFolder.Length)..];
        }

        return key;
    }
}
