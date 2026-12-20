using Mistgate.Persistence;

namespace Mistgate.Server.Http.Auth;

/// <summary>
/// The personal details screen. GET /auth/privacy?playerkey= reads the details the account holds; POST /auth/privacy
/// {PlayerKey, Birth, ZipCode} stores them. Both answer {Code, ZipCode, Birth} with what the account holds afterwards
/// (empty strings when unknown). POST /auth/privacy/country tells whether the details are asked at all.
/// </summary>
public sealed class PrivacyEndpoints : IEndpoint
{
    private const int MaxLength = 16;

    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/privacy/country", () => Api.Ok(new CountryResponse(Api.Success, "ZZ", false)));

        app.MapGet("/auth/privacy", async (HttpContext ctx, GameDbContext db) =>
        {
            var account = await AccountLookup.ByKeyAsync(db, PlayerKeyOf(ctx));

            return Api.Ok(new Response(200, account?.ZipCode ?? "", account?.BirthDate ?? ""));
        });

        app.MapPost("/auth/privacy", async (HttpContext ctx, GameDbContext db) =>
        {
            var req = await Api.Read<Request>(ctx);
            var playerKey = req.PlayerKey.Length > 0 ? req.PlayerKey : PlayerKeyOf(ctx);

            var account = await AccountLookup.ByKeyAsync(db, playerKey);
            if (account is null)
            {
                return Api.Ok(new Response(200, req.ZipCode, req.Birth));
            }

            if (req.Birth.Length > 0)
            {
                account.BirthDate = Clip(req.Birth);
            }

            if (req.ZipCode.Length > 0)
            {
                account.ZipCode = Clip(req.ZipCode);
            }

            await db.SaveChangesAsync();

            return Api.Ok(new Response(200, account.ZipCode ?? "", account.BirthDate ?? ""));
        });
    }

    /// <summary>The player key of the query string (any letter case).</summary>
    private static string PlayerKeyOf(HttpContext ctx) =>
        ctx.Request.Query.FirstOrDefault(pair => pair.Key.Equals("playerkey", StringComparison.OrdinalIgnoreCase))
            .Value.ToString();

    private static string Clip(string value) => value.Length > MaxLength ? value[..MaxLength] : value;

    public sealed record Request
    {
        public string PlayerKey { get; init; } = "";
        public string Birth { get; init; } = "";
        public string ZipCode { get; init; } = "";
    }

    public sealed record Response(int Code, string ZipCode, string Birth);

    public sealed record CountryResponse(string Code, string CountryCode, bool IsPrivacyCountry);
}
