using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Mistgate.Updater.Tests.Infrastructure;

/// <summary>Where the real data lives (read only): the update staging folder, the server's GameData and an installed client.</summary>
public static class TestData
{
    public const string TableRevision = "497922";
    public const string SoundPakName = "Dir.Sound.Attenuation_00_202512091135.pak";
    public const string MapPakName = "Dir_18_202610191335.pak";
    public const string MapNavMeshFile = "NAVIMESH_110511050.bin";

    private static readonly string[] LiveDocuments = ["env.json", "version_check.json", "PatchInfo.json", "datainfo.json"];

    public static string StagingDir { get; } = Metadata("UpdateStagingDir");

    public static string GameDataDir { get; } = Metadata("GameDataDir");

    /// <summary>The installed client folder (environment variable MISTGATE_CLIENT); empty when unset, so tests needing it skip.</summary>
    public static string ClientDir { get; } = Environment.GetEnvironmentVariable("MISTGATE_CLIENT") ?? "";

    public static string LiveDir => Path.Combine(StagingDir, "live");

    public static string StagedPaks => Path.Combine(StagingDir, "Patches");

    public static string TablePak => Path.Combine(StagedPaks, $"TA_{TableRevision}.pak");

    public static string SoundPak => Path.Combine(StagedPaks, SoundPakName);

    /// <summary>The installed client's executable, or null.</summary>
    public static string? ClientExe
    {
        get
        {
            var binaries = Path.Combine(ClientDir, "Binaries", "Win64");

            return Directory.Exists(binaries) ? Directory.EnumerateFiles(binaries, "*.exe").FirstOrDefault() : null;
        }
    }

    public static string ClientPatches => Path.Combine(ClientDir, "Patches");

    /// <summary>The pak key the operator keeps with the staged update (hex).</summary>
    public static string PakKey()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(StagingDir, "pak_key.json")));

        return document.RootElement.GetProperty("key").GetString()!;
    }

    /// <summary>A captured live document, parsed.</summary>
    public static T ReadLive<T>(string name, JsonTypeInfo<T> type)
    {
        return JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(LiveDir, name)), type)!;
    }

    public static bool IsPresent(TestAsset asset)
    {
        return asset switch
        {
            TestAsset.PakKey => File.Exists(Path.Combine(StagingDir, "pak_key.json")),
            TestAsset.SoundPak => File.Exists(SoundPak),
            TestAsset.TablePak => File.Exists(TablePak),
            TestAsset.LiveCaptures => LiveDocuments.All(name => File.Exists(Path.Combine(LiveDir, name))),
            TestAsset.ClientExe => ClientExe is not null,
            TestAsset.ClientPatches => File.Exists(Path.Combine(ClientPatches, MapPakName)),
            TestAsset.GameData => File.Exists(Path.Combine(GameDataDir, "navmesh", MapNavMeshFile)),
            _ => false,
        };
    }

    private static string Metadata(string key)
    {
        return typeof(TestData).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == key)
            .Value!;
    }
}
