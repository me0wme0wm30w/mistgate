using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Config;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Infrastructure.Http;

public sealed class LiveHttpClientTests
{
    private const string Url = "https://cdn.test/file.pak";

    private static readonly byte[] Content = Enumerable.Range(0, 5000).Select(i => (byte)i).ToArray();

    [Fact]
    public async Task APartialDownloadIsResumedWithARangeRequest()
    {
        using var dir = new TempDirectory();
        var destination = dir.Combine("file.pak");
        File.WriteAllBytes(destination + ".part", Content[..1200]);
        var live = new FakeLiveService().File(Url, Content);

        await Client(live).DownloadAsync(Url, destination, CancellationToken.None);

        Assert.Equal(Content, File.ReadAllBytes(destination));
        Assert.False(File.Exists(destination + ".part"));
        Assert.Equal(1200, Assert.Single(live.Requests).Range!.Ranges.Single().From);
    }

    [Fact]
    public async Task AStalePartialFileIsDiscardedAndDownloadedAgain()
    {
        using var dir = new TempDirectory();
        var destination = dir.Combine("file.pak");
        File.WriteAllBytes(destination + ".part", new byte[Content.Length + 10]);
        var live = new FakeLiveService().File(Url, Content);

        await Client(live).DownloadAsync(Url, destination, CancellationToken.None);

        Assert.Equal(Content, File.ReadAllBytes(destination));
        Assert.Equal(2, live.Requests.Count);
        Assert.Null(live.Requests[1].Range);
    }

    [Fact]
    public async Task ARangeIsReadExactly()
    {
        var live = new FakeLiveService().File(Url, Content);

        var bytes = await Client(live).GetRangeAsync(Url, 4000, 100, CancellationToken.None);

        Assert.Equal(Content[4000..4100], bytes);
    }

    [Fact]
    public async Task AServerIgnoringRangesIsAnError()
    {
        var live = new IgnoresRange(Content);

        await Assert.ThrowsAsync<UpdateFailedException>(() => Client(live).GetRangeAsync(Url, 10, 10, CancellationToken.None));
    }

    private static LiveHttpClient Client(HttpMessageHandler handler)
    {
        var settings = new UpdaterSettings { Attempts = 2, RequestTimeoutSeconds = 5 };

        return new LiveHttpClient(new HttpClient(handler), settings, NullLogger<LiveHttpClient>.Instance);
    }

    /// <summary>A CDN answering every request with the whole file (200).</summary>
    private sealed class IgnoresRange(byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
        }
    }
}
