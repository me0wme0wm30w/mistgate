namespace Mistgate.Net.Handling;

/// <summary>
/// The handler also runs on a connection that has not authenticated yet (no Session.AccountId): authentication,
/// reconnect and keep-alive packets. Every other handler of a listener that requires authentication is skipped until
/// then (PacketRouter).
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class BeforeAuthAttribute : Attribute;
