namespace Mistgate.Game.WorldServers;

/// <summary>
/// A pending reconnect: the client was told to reconnect (expedition / conquer start, return, server transfer) and
/// authenticates again on the Gateway; the transit tells the new session which world it is on and which character comes.
/// </summary>
public sealed record WorldTransit(long AccountId, long CharacterId, TransServerType Type, int WorldId, long IssuedAt);
