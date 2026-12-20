using Mistgate.Persistence;

namespace Mistgate.Server.Http.Auth;

/// <summary>POST /auth/push {PlayerKey, IsPushAgree, IsNightPushAgree} -> settings echo.</summary>
public sealed class PushEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/push", async (HttpContext ctx, GameDbContext db) =>
        {
            var req = await Api.Read<Request>(ctx);

            if (await AccountLookup.ByKeyAsync(db, req.PlayerKey) is { } account)
            {
                account.PushAgree = req.IsPushAgree;
                account.NightPushAgree = req.IsNightPushAgree;
                await db.SaveChangesAsync();
            }

            var response = new Response(
                Api.Success,
                req.IsPushAgree ? 1 : 0,
                req.IsNightPushAgree ? 1 : 0,
                DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.ff"));

            return Api.Ok(response);
        });
    }

    public sealed record Request
    {
        public string PlayerKey { get; init; } = "";
        public bool IsPushAgree { get; init; }
        public bool IsNightPushAgree { get; init; }
    }

    public sealed record Response(string Code, int IsPushAgree, int IsNightPushAgree, string PushModifiedDT);
}
