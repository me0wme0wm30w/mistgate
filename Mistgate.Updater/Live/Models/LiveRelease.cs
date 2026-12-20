using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Live.Models;

/// <summary>What the live game currently serves: the newest released client version, its patch location and both manifests.</summary>
public sealed record LiveRelease(ClientVersion Version, PatchLocation Location, DataInfo DataInfo, IReadOnlyList<PatchFile> Paks);
