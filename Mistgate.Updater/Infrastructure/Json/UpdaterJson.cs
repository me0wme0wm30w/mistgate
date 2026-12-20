using System.Text.Json;
using System.Text.Json.Serialization;
using Mistgate.Updater.Installation;
using Mistgate.Updater.Installation.Models;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Infrastructure.Json;

/// <summary>
/// Source-generated serialization of every JSON shape the updater reads or writes. Property names are used as declared (the live
/// documents are PascalCase); the live manifests write numbers as strings. Requests go out compact, like a client's;
/// <see cref="Indented"/> writes the files people read (state, swap journal).
/// </summary>
[JsonSourceGenerationOptions(
    NumberHandling = JsonNumberHandling.AllowReadingFromString,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(EnvDocument))]
[JsonSerializable(typeof(VersionCheckRequest))]
[JsonSerializable(typeof(VersionCheckResponse))]
[JsonSerializable(typeof(PatchInfoDocument))]
[JsonSerializable(typeof(IReadOnlyList<PatchFile>))]
[JsonSerializable(typeof(DataInfo))]
[JsonSerializable(typeof(InstalledData))]
[JsonSerializable(typeof(SwapJournal))]
public sealed partial class UpdaterJson : JsonSerializerContext
{
    private static readonly Lazy<UpdaterJson> IndentedContext = new(CreateIndented);

    public static UpdaterJson Indented => IndentedContext.Value;

    private static UpdaterJson CreateIndented()
    {
        var options = new JsonSerializerOptions(Default.Options)
        {
            TypeInfoResolver = null,
            WriteIndented = true,
        };

        return new UpdaterJson(options);
    }
}
