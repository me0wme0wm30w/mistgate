using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Config;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.Paks;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Paks;

/// <summary>A CDN pak read through ranged requests: small reads share cached blocks, large reads are one request.</summary>
public sealed class HttpRangeStreamTests
{
    private const string Url = "https://cdn.test/WindowsNoEditor/Dir_00_202601011200.pak";

    private static readonly byte[] Content = Enumerable.Range(0, 600_000).Select(i => (byte)(i * 7)).ToArray();

    [Fact]
    public void SmallReadsComeFromOneCachedBlock()
    {
        var live = new FakeLiveService().File(Url, Content);
        using var stream = Open(live);

        var first = new byte[16];
        var second = new byte[16];
        stream.ReadAt(1000, first, 0, first.Length);
        stream.ReadAt(5000, second, 0, second.Length);

        Assert.Equal(Content[1000..1016], first);
        Assert.Equal(Content[5000..5016], second);
        Assert.Single(live.Requests);
    }

    [Fact]
    public void ReadsAcrossBlocksAndLargeReadsAreExact()
    {
        var live = new FakeLiveService().File(Url, Content);
        using var stream = Open(live);

        var across = new byte[100];
        stream.Seek(262_100, SeekOrigin.Begin);
        var read = stream.Read(across, 0, across.Length);

        var large = new byte[300_000];
        stream.ReadAt(200_000, large, 0, large.Length);

        Assert.Equal(100, read);
        Assert.Equal(Content[262_100..262_200], across);
        Assert.Equal(Content[200_000..500_000], large);
        Assert.Equal(0, stream.ReadAt(Content.Length, across, 0, 1));
    }

    private static HttpRangeStream Open(FakeLiveService live)
    {
        var settings = new UpdaterSettings();
        var http = new LiveHttpClient(new HttpClient(live), settings, NullLogger<LiveHttpClient>.Instance);

        return new HttpRangeStream(http, Url, Content.Length, CancellationToken.None);
    }
}
