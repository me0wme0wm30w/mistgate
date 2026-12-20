namespace Mistgate.Server.Http.Misc;

/// <summary>POST /ip/region -> {"Code":"200","RegionCode":"EU"}.</summary>
public sealed class IpRegionEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/ip/region", () => Api.Ok(new Response(Api.Success, "EU")));
    }

    public sealed record Response(string Code, string RegionCode);
}
