namespace Mistgate.Admin.Status;

/// <summary>
/// One world: whether it is open, players whose home world it is online on this node, and on other nodes of a cluster.
/// </summary>
public sealed record AdminWorldStatus(int Id, string Name, string Region, bool Open, int PlayersOnline, int PlayersElsewhere);
