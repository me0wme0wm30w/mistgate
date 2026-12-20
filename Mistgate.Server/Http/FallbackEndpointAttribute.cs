
namespace Mistgate.Server.Http;

/// <summary>Marks catch-all endpoints so they are mapped after specific routes.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class FallbackEndpointAttribute : Attribute;
