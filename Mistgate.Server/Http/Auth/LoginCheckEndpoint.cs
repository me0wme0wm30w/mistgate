using System.Security.Cryptography;
using System.Text;
using Mistgate.Game.Accounts;

namespace Mistgate.Server.Http.Auth;

/// <summary>
/// POST /auth/loginCheck {DeviceID, Channel, TokenID} — automatic re-login of a remembered account: the client keeps the
/// guest DeviceID and the TokenID from checkAuthVerify and sends both back; both are required. Restores the account with
/// the same reply as checkAuthVerify, so a returning player keeps its PlayerKey and isn't asked for terms / date of
/// birth again. An unknown device, a missing token (the client keeps its DeviceID but clears the token on logout) or a
/// token that doesn't match -> <see cref="SignInAgain"/>: the client clears its token and goes back to the guest
/// sign-in, which restores the account from its DeviceID. Only guest accounts are reached, whatever channel the request
/// names.
/// </summary>
public sealed class LoginCheckEndpoint : IEndpoint
{
    /// <summary>
    /// Error code that makes the client forget its saved token and go back to the guest sign-in (it then signs in again
    /// with its DeviceID through /auth/checkAuthVerify). Other codes only show an error.
    /// </summary>
    public const string SignInAgain = "20302";

    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/loginCheck", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        HttpContext ctx,
        AccountService accounts,
        ILogger<LoginCheckEndpoint> log)
    {
        var req = await Api.Read<Request>(ctx);

        var login = CheckAuthVerifyEndpoint.GuestLogin(req.DeviceID);
        var account = string.IsNullOrEmpty(req.DeviceID) ? null : await accounts.FindByLoginAsync(login);
        var reply = account is null ? null : CheckAuthVerifyEndpoint.ResponseFor(account, req.DeviceID, isNew: false);

        if (reply is null || !TokenMatches(reply, req.TokenID))
        {
            log.LogInformation("auth: loginCheck -> unknown device or token");
            return Api.Ok(new CodeResponse(SignInAgain));
        }

        log.LogInformation("auth: loginCheck -> account {Id}", account!.Id);

        return Api.Ok(reply);
    }

    /// <summary>The TokenID the server handed out with the account (the client sends it back); none is refused.</summary>
    private static bool TokenMatches(CheckAuthVerifyEndpoint.Response reply, string? tokenId)
    {
        if (string.IsNullOrEmpty(tokenId))
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(reply.TokenID);
        var presented = Encoding.ASCII.GetBytes(tokenId.ToLowerInvariant());

        return CryptographicOperations.FixedTimeEquals(expected, presented);
    }

    public sealed record Request
    {
        public string DeviceID { get; init; } = "";
        public string Channel { get; init; } = "guest";
        public string? TokenID { get; init; } = "";
    }
}
