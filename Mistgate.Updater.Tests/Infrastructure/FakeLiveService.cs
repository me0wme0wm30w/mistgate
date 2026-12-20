using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Mistgate.Updater.Tests.Infrastructure;

/// <summary>
/// Stands in for the live services and CDN: answers registered URLs (JSON documents, a version check, files with Range support) and
/// records every request. Anything unregistered is a 404, so no test can reach the network.
/// </summary>
public sealed class FakeLiveService : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpRequestMessage, string, HttpResponseMessage>> _routes = new(StringComparer.Ordinal);

    public List<(HttpMethod Method, string Url, RangeHeaderValue? Range, string Body)> Requests { get; } = [];

    public FakeLiveService Json(string url, string json)
    {
        _routes[url] = (_, _) => JsonResponse(json);

        return this;
    }

    /// <summary>A POST endpoint answering from the request body (e.g. the version check).</summary>
    public FakeLiveService Post(string url, Func<string, string> answer)
    {
        _routes[url] = (_, body) => JsonResponse(answer(body));

        return this;
    }

    /// <summary>A file served whole or by HTTP Range (206).</summary>
    public FakeLiveService File(string url, byte[] content)
    {
        _routes[url] = (request, _) => FileResponse(request, content);

        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);

        lock (Requests)
        {
            Requests.Add((request.Method, url, request.Headers.Range, body));
        }

        if (!_routes.TryGetValue(url, out var route))
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        return route(request, body);
    }

    private static HttpResponseMessage JsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }

    private static HttpResponseMessage FileResponse(HttpRequestMessage request, byte[] content)
    {
        if (request.Headers.Range?.Ranges.SingleOrDefault() is not { } range)
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
        }

        var from = range.From ?? content.Length - range.To!.Value;
        var to = range.From is null ? content.Length - 1 : Math.Min(range.To ?? content.Length - 1, content.Length - 1);

        if (from >= content.Length)
        {
            return new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable);
        }

        var slice = new ByteArrayContent(content, (int)from, (int)(to - from + 1));
        slice.Headers.ContentRange = new ContentRangeHeaderValue(from, to, content.Length);

        return new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = slice };
    }
}
