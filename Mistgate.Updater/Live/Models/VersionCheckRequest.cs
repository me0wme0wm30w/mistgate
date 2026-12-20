namespace Mistgate.Updater.Live.Models;

/// <summary>The version-check body a client posts (addresses are left empty).</summary>
public sealed record VersionCheckRequest(string Version, string StoreType, string IpAddress, string MacAddress);
