using System.Reflection;

namespace Mistgate.Server.Http;

public static class EndpointDiscovery
{
    /// <summary>
    /// Instantiate and map every IEndpoint in the assembly. Endpoint classes must have a parameterless constructor;
    /// request handlers take their dependencies as delegate parameters (minimal-API DI).
    /// </summary>
    public static int MapEndpoints(this WebApplication app)
    {
        // Fallbacks are mapped last so specific routes win.
        var endpoints = typeof(IEndpoint).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(IEndpoint).IsAssignableFrom(type))
            .OrderBy(type => type.GetCustomAttribute<FallbackEndpointAttribute>() is not null)
            .Select(type => (IEndpoint)Activator.CreateInstance(type)!)
            .ToList();

        foreach (var endpoint in endpoints)
        {
            endpoint.Map(app);
        }

        return endpoints.Count;
    }
}
