using CUE4Parse.Encryption.Aes;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Paks;
using Mistgate.Updater.Tables;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Tables;

/// <summary>The real table pak against the md5s the live table manifest lists.</summary>
public sealed class TableExtractorTests
{
    [FactWhen(TestAsset.TablePak, TestAsset.PakKey, TestAsset.LiveCaptures)]
    public async Task EveryTableIsExtractedAndMatchesDataInfo()
    {
        using var dir = new TempDirectory();
        var dataInfo = TestData.ReadLive("datainfo.json", UpdaterJson.Default.DataInfo);
        using var pak = PakOpener.OpenLocal(TestData.TablePak, new FAesKey("0x" + TestData.PakKey()));

        var tables = await TableExtractor.ExtractAsync(pak, dataInfo, dir.Path, CancellationToken.None);

        Assert.Equal(1179, tables.Count);
        Assert.Equal(dataInfo.FilesByName(), tables.Where(t => dataInfo.FilesByName().ContainsKey(t.Key)).ToDictionary());
        Assert.Equal(TestData.TableRevision, File.ReadAllText(Path.Combine(dir.Path, TableExtractor.RevisionFileName)).Trim());
        Assert.True(File.Exists(Path.Combine(dir.Path, "STAGE.csv")));
    }
}
