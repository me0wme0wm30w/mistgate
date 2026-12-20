
namespace Mistgate.Server.Http.Misc;

/// <summary>
/// Anything unknown under /auth or elsewhere: generic success, logged as a warning so it gets implemented.
/// </summary>
[FallbackEndpoint]
public sealed class FallbackEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.Map("/auth/{**rest}", (string rest, ILogger<FallbackEndpoints> log) =>
        {
            log.LogWarning("HTTP UNHANDLED /auth/{Rest} -> generic success", rest);
            return Api.Ok(new CodeResponse());
        });

        app.MapFallback((HttpContext ctx, ILogger<FallbackEndpoints> log) =>
        {
            log.LogWarning("HTTP UNHANDLED {Method} {Path} -> generic success", ctx.Request.Method, ctx.Request.Path);
            return Api.Ok(new CodeResponse());
        });
    }
}
