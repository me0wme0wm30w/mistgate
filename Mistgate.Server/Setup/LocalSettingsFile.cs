using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mistgate.Server.Readiness;

namespace Mistgate.Server.Setup;

/// <summary>
/// The operator's appsettings.local.json, edited in place: the setup command sets single values under "Mistgate" and keeps
/// every other value (comments are not kept). A missing file starts empty.
/// </summary>
public sealed class LocalSettingsFile
{
    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Indented, and readable: quotes, apostrophes and angle brackets are written as they are.</summary>
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly JsonObject _root;

    private LocalSettingsFile(string path, JsonObject root, bool existed)
    {
        Path = path;
        _root = root;
        Existed = existed;
    }

    public string Path { get; }

    /// <summary>The file was there before (it is merged into, not created).</summary>
    public bool Existed { get; }

    public static LocalSettingsFile Load(string path)
    {
        if (!File.Exists(path))
        {
            return new LocalSettingsFile(path, new JsonObject(), existed: false);
        }

        var text = File.ReadAllText(path);
        var node = text.Trim().Length == 0 ? new JsonObject() : JsonNode.Parse(text, documentOptions: ReadOptions);
        if (node is not JsonObject root)
        {
            throw new InvalidDataException($"{path} does not hold a JSON object");
        }

        return new LocalSettingsFile(path, root, existed: true);
    }

    /// <summary>
    /// Puts <paramref name="version"/> first in Mistgate:ClientVersions; other listed versions stay, example placeholders go.
    /// </summary>
    public void SetClientVersion(string version)
    {
        List<string> others = Section()["ClientVersions"] is JsonArray existing
            ? [.. existing.Select(entry => entry?.ToString() ?? "").Where(entry => !ReadinessCheck.IsUnset(entry) && entry != version)]
            : [];

        var versions = new JsonArray();
        foreach (var entry in others.Prepend(version).Distinct())
        {
            versions.Add(entry);
        }

        Section()["ClientVersions"] = versions;
    }

    public void SetString(string key, string value)
    {
        Section()[key] = value;
    }

    /// <summary>Sets one value under Mistgate:Updater.</summary>
    public void SetUpdaterValue(string key, JsonNode value)
    {
        if (Section()["Updater"] is not JsonObject updater)
        {
            updater = new JsonObject();
            Section()["Updater"] = updater;
        }

        updater[key] = value;
    }

    public void Save()
    {
        var directory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path));
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(Path, _root.ToJsonString(WriteOptions) + Environment.NewLine);
    }

    private JsonObject Section()
    {
        if (_root["Mistgate"] is JsonObject section)
        {
            return section;
        }

        section = new JsonObject();
        _root["Mistgate"] = section;

        return section;
    }
}
