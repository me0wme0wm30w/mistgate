using Microsoft.AspNetCore.Routing;

namespace Mistgate.Admin.Api;

/// <summary>One group of admin API routes, mapped under /admin/api. Implementations are discovered at startup.</summary>
public interface IAdminEndpoints
{
    void Map(RouteGroupBuilder api);
}
