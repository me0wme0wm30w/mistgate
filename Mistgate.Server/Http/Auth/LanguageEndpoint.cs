using Mistgate.Persistence;

namespace Mistgate.Server.Http.Auth;

/// <summary>POST /auth/language {PlayerKey, LanguageCode} -> {"Code":"200"}.</summary>
public sealed class LanguageEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/language", async (HttpContext ctx, GameDbContext db) =>
        {
            var req = await Api.Read<Request>(ctx);

            var account = await AccountLookup.ByKeyAsync(db, req.PlayerKey);
            if (account is not null && !string.IsNullOrEmpty(req.LanguageCode))
            {
                account.LanguageCode = req.LanguageCode;
                await db.SaveChangesAsync();
            }

            return Api.Ok(new CodeResponse());
        });
    }

    public sealed record Request
    {
        public string PlayerKey { get; init; } = "";
        public string LanguageCode { get; init; } = "";
    }
}
