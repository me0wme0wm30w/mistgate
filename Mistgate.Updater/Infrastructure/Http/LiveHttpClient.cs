using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Updater.Exceptions;

namespace Mistgate.Updater.Infrastructure.Http;

/// <summary>
/// Read-only access to the official live services and content CDN. Transient failures up to the response headers are retried by the
/// HTTP client's resilience pipeline (<see cref="UpdaterHttpResilience"/>). Bodies are streamed with an idle timeout
/// (<see cref="UpdaterSettings.RequestTimeoutSeconds"/> without progress), so large downloads have no fixed time limit, and an
/// interrupted download resumes where it stopped (HTTP Range).
/// </summary>
public sealed class LiveHttpClient(HttpClient http, UpdaterSettings settings, ILogger<LiveHttpClient> log)
{
    private const int BufferSize = 1 << 16;

    private readonly TimeSpan _idleTimeout = TimeSpan.FromSeconds(Math.Max(1, settings.RequestTimeoutSeconds));

    public async Task<T> GetJsonAsync<T>(string url, JsonTypeInfo<T> type, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        return await SendForJsonAsync(request, type, ct);
    }

    public async Task<TResponse> PostJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        JsonTypeInfo<TRequest> requestType,
        JsonTypeInfo<TResponse> responseType,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body, requestType),
        };

        return await SendForJsonAsync(request, responseType, ct);
    }

    /// <summary>Bytes [offset, offset + count) of a remote file (HTTP Range); the server must answer 206 with exactly that range.</summary>
    public async Task<byte[]> GetRangeAsync(string url, long offset, int count, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Range = new RangeHeaderValue(offset, offset + count - 1);

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        if (response.StatusCode != HttpStatusCode.PartialContent)
        {
            throw new UpdateFailedException($"{url}: range request answered {(int)response.StatusCode}, not 206");
        }

        using var buffer = new MemoryStream(count);
        await CopyBodyAsync(response, buffer, ct);

        if (buffer.Length != count)
        {
            throw new IOException($"{url}: {buffer.Length} of {count} range bytes received");
        }

        return buffer.ToArray();
    }

    /// <summary>
    /// Downloads a file to <paramref name="destination"/> through "&lt;destination&gt;.part". A body that breaks off is resumed with
    /// an HTTP Range request (up to <see cref="UpdaterSettings.Attempts"/> times, and across boots). The destination only appears once
    /// the body is complete; the caller verifies its content.
    /// </summary>
    public async Task DownloadAsync(string url, string destination, CancellationToken ct)
    {
        var attempts = Math.Max(1, settings.Attempts);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await DownloadOnceAsync(url, destination, ct);
                return;
            }
            catch (Exception e) when (attempt < attempts && e is IOException or TimeoutException)
            {
                log.LogWarning(
                    "updater: {Url} broke off ({Error}); resuming, attempt {Next} of {Attempts}",
                    url,
                    e.Message,
                    attempt + 1,
                    attempts);
            }
        }
    }

    private async Task DownloadOnceAsync(string url, string destination, CancellationToken ct)
    {
        var part = destination + ".part";
        var have = File.Exists(part) ? new FileInfo(part).Length : 0;

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (have > 0)
        {
            request.Headers.Range = new RangeHeaderValue(have, null);
        }

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            // the partial file is not a prefix of the current file: start over
            File.Delete(part);
            throw new IOException($"{url}: stale partial download discarded");
        }

        response.EnsureSuccessStatusCode();

        var resume = have > 0 && response.StatusCode == HttpStatusCode.PartialContent;
        log.LogInformation(
            "updater: downloading {Url} ({Bytes} bytes{Resume})",
            url,
            response.Content.Headers.ContentLength,
            resume ? $", resuming at {have}" : "");

        var mode = resume ? FileMode.Append : FileMode.Create;

        await using (var file = new FileStream(part, mode, FileAccess.Write, FileShare.None, BufferSize, useAsync: true))
        {
            await CopyBodyAsync(response, file, ct);
        }

        File.Move(part, destination, overwrite: true);
    }

    private async Task<T> SendForJsonAsync<T>(HttpRequestMessage request, JsonTypeInfo<T> type, CancellationToken ct)
    {
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        using var body = new MemoryStream();
        await CopyBodyAsync(response, body, ct);
        body.Position = 0;

        try
        {
            var value = await JsonSerializer.DeserializeAsync(body, type, ct);

            return value ?? throw new UpdateFailedException($"{request.RequestUri}: empty JSON document");
        }
        catch (JsonException e)
        {
            throw new UpdateFailedException($"{request.RequestUri}: unexpected JSON ({e.Message})", e);
        }
    }

    /// <summary>Copies a response body; a pause longer than the idle timeout fails it (reported as <see cref="TimeoutException"/>).</summary>
    private async Task CopyBodyAsync(HttpResponseMessage response, Stream destination, CancellationToken ct)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
        idle.CancelAfter(_idleTimeout);

        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(idle.Token);
            var buffer = new byte[BufferSize];

            int read;
            while ((read = await body.ReadAsync(buffer, idle.Token)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, read), ct);
                idle.CancelAfter(_idleTimeout);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"{response.RequestMessage?.RequestUri}: no data for {_idleTimeout.TotalSeconds:0} s");
        }
    }
}
