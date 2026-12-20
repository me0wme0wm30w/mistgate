using System.Text.Json.Serialization;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Installation.Models;

/// <summary>
/// What is installed in GameData (update-state.json): the client version and patch path the server announces, the data revision
/// and md5 of every table on disk, and the content manifest the navmesh files correspond to (to tell which maps changed since).
/// </summary>
public sealed record InstalledData(
    string ClientVersion,
    string DataRevision,
    string PatchRootUrl,
    string PatchSubPath,
    IReadOnlyDictionary<string, string> Tables,
    IReadOnlyList<PatchFile> NavMeshPaks,
    DateTimeOffset UpdatedUtc)
{
    [JsonIgnore]
    public PatchLocation Location => new(PatchRootUrl, PatchSubPath);
}
