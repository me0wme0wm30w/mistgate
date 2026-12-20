namespace Mistgate.Updater.Live.Models;

/// <summary>Version-check answer: Code "200" with Data on success, e.g. "10104" (invalid version) for a store not yet registered.</summary>
public sealed record VersionCheckResponse(string Code, string? Msg, VersionCheckData? Data)
{
    public const string Success = "200";
}
