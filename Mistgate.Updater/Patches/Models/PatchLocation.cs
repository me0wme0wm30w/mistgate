namespace Mistgate.Updater.Patches.Models;

/// <summary>
/// One release on the content CDN: PatchRootUrl + PatchSubPath ("resource/&lt;data revision&gt;/&lt;hash&gt;/") from the version check.
/// Under it: the content manifest and the paks it lists, the table manifest and the table pak.
/// </summary>
public sealed record PatchLocation(string RootUrl, string SubPath)
{
    public const string PlatformDir = "WindowsNoEditor";

    public string BaseUrl => RootUrl.TrimEnd('/') + "/" + SubPath.Trim('/') + "/";

    public string ManifestUrl => $"{BaseUrl}{PlatformDir}/PatchInfo.json";

    public string DataInfoUrl => $"{BaseUrl}Data/datainfo.json";

    public string PakUrl(string fileName) => $"{BaseUrl}{PlatformDir}/{Uri.EscapeDataString(fileName)}";

    public string TablePakUrl(string revision) => $"{BaseUrl}Data/{TablePakName(revision)}";

    public static string TablePakName(string revision) => $"TA_{revision}.pak";
}
