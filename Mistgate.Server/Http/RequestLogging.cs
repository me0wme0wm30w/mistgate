using Mistgate.Net;

namespace Mistgate.Server.Http;

/// <summary>
/// Logs every request (with body) and its status, so unknown client endpoints show up immediately. Bodies sent to the
/// admin panel (/admin: passwords, tokens) are never logged; credentials in other bodies and in query strings (PlayerKey,
/// DeviceID, TokenID, access tokens) are masked (Net.LogRedaction), and a body to the account endpoints (/auth) that is not JSON is
/// masked whole.
/// </summary>
public static class RequestLogging
{
    private const int MaxLoggedBodyLength = 2000;
    private const string AdminPath = "/admin";
    private const string AuthPath = "/auth";

    public static void UseRequestLogging(this WebApplication app, ILogger log)
    {
        app.Use(async (ctx, next) =>
        {
            var request = ctx.Request;
            var body = LogRedaction.Json(await ReadBodyAsync(request), request.Path.StartsWithSegments(AuthPath));
            var loggedBody = body.Length > MaxLoggedBodyLength ? body[..MaxLoggedBodyLength] : body;
            log.LogInformation(
                "HTTP {Method} {Path}{Query} {Body}",
                request.Method,
                request.Path,
                LogRedaction.Query(request.QueryString.Value ?? ""),
                loggedBody);

            await next();

            log.LogInformation("HTTP {Method} {Path} -> {Status}", request.Method, request.Path, ctx.Response.StatusCode);
        });
    }

    /// <summary>Reads the body and rewinds it, so the endpoint can read it again.</summary>
    private static async Task<string> ReadBodyAsync(HttpRequest request)
    {
        if (request.ContentLength is not > 0 || request.Path.StartsWithSegments(AdminPath))
        {
            return "";
        }

        request.EnableBuffering();
        var body = await new StreamReader(request.Body).ReadToEndAsync();
        request.Body.Position = 0;

        return body;
    }
}
