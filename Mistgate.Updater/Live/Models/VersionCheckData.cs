namespace Mistgate.Updater.Live.Models;

/// <summary>The part of a successful version-check answer the updater uses: where the content patches of this release are.</summary>
public sealed record VersionCheckData(string PatchRootUrl, string PatchSubPath);
