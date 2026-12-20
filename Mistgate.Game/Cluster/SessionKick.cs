namespace Mistgate.Game.Cluster;

/// <summary>
/// An account logged in again elsewhere: the node holding <see cref="SessionId"/> closes that connection.
/// </summary>
public sealed record SessionKick(string FromNode, long AccountId, long SessionId);
