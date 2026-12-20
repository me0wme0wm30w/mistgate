using Mistgate.Protocol;

namespace Mistgate.Net.Handling;

/// <summary>Marks a class as the handler for one client request.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class PacketAttribute(PacketType request) : Attribute
{
    public PacketType Request { get; } = request;
}
