
namespace Mistgate.Net.Handling;

/// <summary>
/// Marks a handler whose request has no server-side effect in the official game either (pure client notifications,
/// heartbeats, client-side UI events): the handler only acknowledges / logs on purpose. tools/codegen/handler_audit.py
/// reports these separately instead of flagging them as log-only / reply-only gaps.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class NoServerEffectAttribute(string reason) : Attribute
{
    /// <summary>Why the official server does nothing with the request.</summary>
    public string Reason { get; } = reason;
}
