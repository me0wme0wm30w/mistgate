using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Mistgate.Domain.Accounts;
using Mistgate.Game.Accounts;

namespace Mistgate.Server.Http.Auth;

/// <summary>
/// POST /auth/checkAuthVerify — guest sign-in: an empty DeviceID creates a new guest account (with a new random
/// DeviceID), a known one restores it. The request sends no TokenID here, so the DeviceID alone restores a guest. Only
/// guest accounts are reached: the account is always "guest:{DeviceID}", never a login the request names. A provider
/// sign-in (an access token of another channel) cannot be verified by this server and is refused. The returned
/// PlayerKey/TokenID go to CLIENT_FRONT_SERVICE_AUTH and /auth/loginCheck.
/// </summary>
public sealed class CheckAuthVerifyEndpoint : IEndpoint
{
    private const string LowerAlphabet = "abcdefghijklmnopqrstuvwxyz0123456789";
    private const string MixedAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    private const int DeviceGroupLength = 4;
    private const int LinkIdLength = 8;
    private const int MaxDeviceIdLength = 64;

    /// <summary>Error code for a sign-in this server cannot accept (a provider token it cannot verify).</summary>
    public const string Refused = "4003";

    /// <summary>The account login of a guest device.</summary>
    public static string GuestLogin(string deviceId) => $"guest:{deviceId}";

    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/checkAuthVerify", HandleAsync);
    }

    /// <summary>Account login reply, shared with /auth/loginCheck (a remembered guest device).</summary>
    public static Response ResponseFor(Account account, string deviceId, bool isNew)
    {
        var tokenHash = SHA256.HashData(Encoding.UTF8.GetBytes(account.PlayerKey + deviceId));

        return new Response
        {
            PlayerKey = account.PlayerKey,
            CSKey = Convert.ToBase64String(Encoding.ASCII.GetBytes(account.PlayerKey)),
            TokenID = Convert.ToHexString(tokenHash).ToLowerInvariant(),
            DeviceID = deviceId,
            LinkID = deviceId.Length >= LinkIdLength ? deviceId[^LinkIdLength..] : deviceId,
            IsNewUser = isNew,
            IsPushAgree = account.PushAgree,
            IsNightPushAgree = account.NightPushAgree,
            LanguageCode = account.LanguageCode,
            AgreeTermsDT = account.TermsAgreedAt?.ToString("yyyy-MM-dd HH:mm:ss.ff"),
        };
    }

    private static async Task<IResult> HandleAsync(
        HttpContext ctx,
        AccountService accounts,
        ILogger<CheckAuthVerifyEndpoint> log)
    {
        var req = await Api.Read<Request>(ctx);

        var deviceId = req.DeviceID;
        var isNew = string.IsNullOrEmpty(deviceId);
        if (isNew)
        {
            deviceId = NewDeviceId();
        }

        var isGuest = req.Channel == "guest" || string.IsNullOrEmpty(req.AccessToken);
        if (!isGuest || deviceId.Length > MaxDeviceIdLength)
        {
            log.LogWarning("auth: sign-in on channel {Channel} refused (only guest sign-in is accepted)", req.Channel);
            return Api.Ok(new CodeResponse(Refused));
        }

        var (account, _) = await accounts.GetOrCreateAsync(GuestLogin(deviceId));

        // Device ids, logins and tokens are credentials: only the account id is logged.
        log.LogInformation("auth: guest sign-in -> account {Id} new={New}", account.Id, isNew);

        return Api.Ok(ResponseFor(account, deviceId, isNew));
    }

    /// <summary>Live format: four groups of four lowercase characters, then an 8-character link id.</summary>
    private static string NewDeviceId()
    {
        var groups = Enumerable.Range(0, 4).Select(_ => RandomText(LowerAlphabet, DeviceGroupLength));
        var linkId = RandomText(MixedAlphabet, LinkIdLength);

        return string.Join("-", groups) + "-" + linkId;
    }

    private static string RandomText(string alphabet, int length)
    {
        var characters = Enumerable.Range(0, length)
            .Select(_ => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)])
            .ToArray();

        return new string(characters);
    }

    public sealed record Request
    {
        public string UserAgent { get; init; } = "";
        public string Channel { get; init; } = "guest";
        public string DeviceID { get; init; } = "";
        public string AccessToken { get; init; } = "";
        public string AccessSecret { get; init; } = "";
        public string FCMToken { get; init; } = "";
    }

    public sealed record Response
    {
        public string Code { get; init; } = Api.Success;
        public string PlayerKey { get; init; } = "";
        public string CSKey { get; init; } = "";
        public string TokenID { get; init; } = "";
        public string DeviceID { get; init; } = "";
        public string LinkID { get; init; } = "";

        [JsonPropertyName("isLinkPW")]
        public bool IsLinkPW { get; init; }

        [JsonPropertyName("isGoogleLinked")]
        public bool IsGoogleLinked { get; init; }

        [JsonPropertyName("isFacebookLinked")]
        public bool IsFacebookLinked { get; init; }

        [JsonPropertyName("isAppleLinked")]
        public bool IsAppleLinked { get; init; }

        [JsonPropertyName("isSteamLinked")]
        public bool IsSteamLinked { get; init; }

        [JsonPropertyName("isNewUser")]
        public bool IsNewUser { get; init; }

        /// <summary>Always true: a sign-in not marked verified opens the HumanAuthURL captcha page on every login.</summary>
        [JsonPropertyName("isHumanVerified")]
        public bool IsHumanVerified { get; init; } = true;

        public bool IsPushAgree { get; init; }
        public bool IsNightPushAgree { get; init; }
        public string LanguageCode { get; init; } = "en";
        public string? AgreeTermsDT { get; init; }
    }
}
