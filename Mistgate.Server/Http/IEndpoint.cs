
namespace Mistgate.Server.Http;

/// <summary>One HTTP route (or a tightly related pair). Implementations are discovered and mapped at startup.</summary>
public interface IEndpoint
{
    void Map(IEndpointRouteBuilder app);
}
