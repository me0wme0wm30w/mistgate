using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Patches;

/// <summary>The live documents as the services write them: numbers as strings, steps next to TargetPlatform, folders in datainfo.</summary>
public sealed class ManifestParsingTests
{
    private const string PatchInfo = """
        {"PatchInfos":{"Step0":[{"FileName":"Dir_00_202607071054.pak","Size":"25921902","Crc":"373426131","Version":"642"}],
        "Step1":[{"FileName":"Dir.UI_06_202611241021.pak","Size":"11099831","Crc":"4000000000","Version":"1"}],
        "TargetPlatform":"WindowsNoEditor"}}
        """;

    private const string DataInfoJson = """
        {"Revision":"497922","List":[{"name":"","files":{"STAGE.csv":"ABCDEF"}},
        {"name":"SectorGrade","files":{"SECTOR_GRADE_1.csv":"0123"}}]}
        """;

    [Fact]
    public void PatchInfoListsEveryStepsPaks()
    {
        var manifest = JsonSerializer.Deserialize(PatchInfo, UpdaterJson.Default.PatchInfoDocument)!;
        var files = manifest.PatchInfos.Files();

        Assert.Equal("WindowsNoEditor", manifest.PatchInfos.TargetPlatform);
        Assert.Equal(["Dir_00_202607071054.pak", "Dir.UI_06_202611241021.pak"], files.Select(f => f.FileName));
        Assert.Equal(25921902, files[0].Size);
        Assert.Equal(4000000000u, files[1].Crc);
    }

    [Fact]
    public void DataInfoIsFlattenedTheWayTablesAreInstalled()
    {
        var info = JsonSerializer.Deserialize(DataInfoJson, UpdaterJson.Default.DataInfo)!;

        Assert.Equal("abcdef", info.FilesByPath()["STAGE.csv"]);
        Assert.Equal("0123", info.FilesByPath()["SectorGrade/SECTOR_GRADE_1.csv"]);
        Assert.Equal("0123", info.FilesByName()["SECTOR_GRADE_1.csv"]);
    }

    [FactWhen(TestAsset.LiveCaptures)]
    public void CapturedLiveDocumentsParse()
    {
        var env = Read(UpdaterJson.Default.EnvDocument, "env.json");
        var versionCheck = Read(UpdaterJson.Default.VersionCheckResponse, "version_check.json");
        var manifest = Read(UpdaterJson.Default.PatchInfoDocument, "PatchInfo.json");
        var dataInfo = Read(UpdaterJson.Default.DataInfo, "datainfo.json");

        var production = env.ServiceUrlFor(ClientVersion.Parse("1.138.1"))!;
        Assert.Contains(ClientVersion.Parse("1.138.1"), env.VersionsServedBy(production));
        Assert.DoesNotContain(ClientVersion.Parse("1.138.2"), env.VersionsServedBy(production));

        Assert.Equal("200", versionCheck.Code);
        Assert.Equal("resource/497922/787588bff4cf71d95e176cc0/", versionCheck.Data!.PatchSubPath);
        Assert.Equal(385, manifest.PatchInfos.Files().Count);
        Assert.Equal("497922", dataInfo.Revision);
        Assert.Equal(1179, dataInfo.FilesByName().Count);
    }

    private static T Read<T>(JsonTypeInfo<T> type, string name)
    {
        return JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(TestData.LiveDir, name)), type)!;
    }
}
