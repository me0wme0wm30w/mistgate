using Microsoft.AspNetCore.Routing;

namespace Mistgate.Admin.Api;

/// <summary>Maps every <see cref="IAdminEndpoints"/> of this assembly (each needs a parameterless constructor).</summary>
public static class AdminEndpointDiscovery
{
    public static int MapAll(RouteGroupBuilder api)
    {
        var groups = typeof(IAdminEndpoints).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(IAdminEndpoints).IsAssignableFrom(type))
            .OrderBy(type => type.Name)
            .Select(type => (IAdminEndpoints)Activator.CreateInstance(type)!)
            .ToList();

        foreach (var group in groups)
        {
            group.Map(api);
        }

        return groups.Count;
    }
}
