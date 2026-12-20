using System.Text.Json.Serialization;
using Mistgate.Updater.Patches.Serialization;

namespace Mistgate.Updater.Patches.Models;

/// <summary>The content manifest's "PatchInfos": pak lists per download step ("Step0", ...) next to "TargetPlatform".</summary>
[JsonConverter(typeof(PatchInfoStepsConverter))]
public sealed record PatchInfoSteps(IReadOnlyDictionary<string, IReadOnlyList<PatchFile>> Steps, string TargetPlatform)
{
    /// <summary>Every pak of every step, in manifest order.</summary>
    public IReadOnlyList<PatchFile> Files()
    {
        return Steps.Values.SelectMany(step => step).ToList();
    }
}
