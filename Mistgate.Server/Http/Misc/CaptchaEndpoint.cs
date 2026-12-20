namespace Mistgate.Server.Http.Misc;

/// <summary>HumanAuthURL captcha page: nothing to verify on a private server.</summary>
public sealed class CaptchaEndpoint : IEndpoint
{
    private const string VerifiedPage =
        "<html><body style='background:#111;color:#ccc;font-family:sans-serif'><p>Verified.</p></body></html>";

    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/web/captcha/auth", () => Results.Content(VerifiedPage, "text/html"));
    }
}
