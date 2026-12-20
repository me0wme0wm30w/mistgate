using Mistgate.Persistence;

namespace Mistgate.Server.Http.Auth;

/// <summary>POST /auth/agreeTerms {PlayerKey, TermsType} -> {"Code":200} (numeric, as live).</summary>
public sealed class AgreeTermsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/agreeTerms", async (HttpContext ctx, GameDbContext db) =>
        {
            var req = await Api.Read<Request>(ctx);

            if (await AccountLookup.ByKeyAsync(db, req.PlayerKey) is { } account)
            {
                account.TermsAgreedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }

            return Api.Ok(new NumericCodeResponse());
        });
    }

    public sealed record Request
    {
        public string PlayerKey { get; init; } = "";
        public int TermsType { get; init; }
    }
}
