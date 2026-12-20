namespace Mistgate.Updater.Live.Models;

/// <summary>
/// The official bootstrap document: a setting per client version (BaseSetting), optionally overridden for every version (OverrideSetting).
/// Released versions share the production version-check URL; beta and stage builds use their own.
/// </summary>
public sealed record EnvDocument(IReadOnlyDictionary<string, EnvVersionSetting> BaseSetting, EnvVersionSetting? OverrideSetting)
{
    /// <summary>Version-check URL a client of <paramref name="version"/> uses, or null when the document does not list it.</summary>
    public string? ServiceUrlFor(ClientVersion version)
    {
        if (!BaseSetting.TryGetValue(version.ToString(), out var setting))
        {
            return null;
        }

        return (OverrideSetting ?? setting).ServiceUrl;
    }

    /// <summary>Every listed version whose version check runs at <paramref name="serviceUrl"/>, newest first.</summary>
    public IReadOnlyList<ClientVersion> VersionsServedBy(string serviceUrl)
    {
        var versions = new List<ClientVersion>();

        foreach (var key in BaseSetting.Keys)
        {
            if (ClientVersion.TryParse(key, out var version)
                && string.Equals(ServiceUrlFor(version), serviceUrl, StringComparison.OrdinalIgnoreCase))
            {
                versions.Add(version);
            }
        }

        versions.Sort((a, b) => b.CompareTo(a));
        return versions;
    }
}
