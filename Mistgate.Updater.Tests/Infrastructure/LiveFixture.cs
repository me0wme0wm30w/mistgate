using Mistgate.Config;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Tests.Infrastructure;

/// <summary>
/// A small live game for <see cref="FakeLiveService"/>: a bootstrap document with released and stage versions, a version check that, like the
/// live one, rejects the Xsolla store and accepts only the live version, and the manifests of a patch location.
/// </summary>
public static class LiveFixture
{
    public const string EnvUrl = "https://env.test/env.json";
    public const string ServiceUrl = "https://version.test/check";
    public const string StageServiceUrl = "https://stage.test/check";
    public const string CdnRoot = "https://cdn.test/";
    public const string InvalidVersion = "10104";

    /// <summary>A bootstrap document listing <paramref name="released"/> on the production service and one newer stage build.</summary>
    public static string EnvJson(params string[] released)
    {
        var settings = released.ToDictionary(v => v, _ => new Dictionary<string, string> { ["TestServiceUrl"] = ServiceUrl });
        settings["9.9.9"] = new Dictionary<string, string> { ["TestServiceUrl"] = StageServiceUrl };

        return JsonSerializer.Serialize(new { BaseSetting = settings });
    }

    /// <summary>Registers the bootstrap document, the version check and the manifests of <paramref name="subPath"/> for the live version.</summary>
    public static FakeLiveService ServeRelease(
        this FakeLiveService live,
        string liveVersion,
        string subPath,
        DataInfo dataInfo,
        IReadOnlyList<PatchFile> paks,
        params string[] released)
    {
        var location = new PatchLocation(CdnRoot, subPath);

        return live
            .Json(EnvUrl, EnvJson(released))
            .Post(ServiceUrl, body => VersionCheck(body, liveVersion, subPath))
            .Json(location.DataInfoUrl, JsonSerializer.Serialize(dataInfo, UpdaterJson.Default.DataInfo))
            .Json(location.ManifestUrl, ManifestJson(paks));
    }

    /// <summary>The manifest of another patch location (e.g. the installed one).</summary>
    public static FakeLiveService ServeManifest(this FakeLiveService live, string subPath, IReadOnlyList<PatchFile> paks)
    {
        return live.Json(new PatchLocation(CdnRoot, subPath).ManifestUrl, ManifestJson(paks));
    }

    public static DataInfo DataInfo(string revision, IReadOnlyDictionary<string, string> files)
    {
        return new DataInfo(revision, [new DataInfoGroup("", files)]);
    }

    public static string Md5(string content)
    {
        return Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(content)));
    }

    private static string ManifestJson(IReadOnlyList<PatchFile> paks)
    {
        var steps = new PatchInfoSteps(new Dictionary<string, IReadOnlyList<PatchFile>> { ["Step0"] = paks }, PatchLocation.PlatformDir);

        return JsonSerializer.Serialize(new PatchInfoDocument(steps), UpdaterJson.Default.PatchInfoDocument);
    }

    private static string VersionCheck(string body, string liveVersion, string subPath)
    {
        using var request = JsonDocument.Parse(body);
        var version = request.RootElement.GetProperty("Version").GetString();
        var store = request.RootElement.GetProperty("StoreType").GetString();

        if (version != liveVersion || store == "7")
        {
            return JsonSerializer.Serialize(new { Code = InvalidVersion, Msg = "Invalid version" });
        }

        var data = new { PatchRootUrl = CdnRoot, PatchSubPath = subPath };

        return JsonSerializer.Serialize(new { Code = "200", Msg = "Success", Data = data });
    }
}
