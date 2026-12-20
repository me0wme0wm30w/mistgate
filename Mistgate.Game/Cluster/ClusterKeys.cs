namespace Mistgate.Game.Cluster;

/// <summary>
/// Names of the shared store keys and bus channels (Mistgate.Cluster.IClusterStore / IClusterBus) the game uses.
/// </summary>
public static class ClusterKeys
{
    /// <summary>Hash of <see cref="NodeLoad"/> per node id (server list counts, visitor caps).</summary>
    public const string Nodes = "nodes";

    /// <summary>Channel every node listens on (fan-outs: guild, alliance, announcements, friend notices).</summary>
    public const string Everyone = "all:packets";

    /// <summary>
    /// Channel every node listens on for clan chat lines (each node keeps the clan chat backlog of its players).
    /// </summary>
    public const string GuildChat = "all:guild-chat";

    /// <summary>Channel every node listens on for operator settings changes (Game.Settings).</summary>
    public const string Settings = "all:settings";

    /// <summary>Lease of the cross-server stages / Domination server.</summary>
    public const string CrossServerLease = "cross-server";

    public static string Presence(long characterId) => $"presence:{characterId}";

    public static string Account(long accountId) => $"account:{accountId}";

    public static string Ticket(string authKey) => $"ticket:{authKey}";

    public static string SpentTicket(string authKey) => $"ticket-spent:{authKey}";

    public static string Transit(long accountId) => $"transit:{accountId}";

    public static string Visit(long characterId) => $"visit:{characterId}";

    public static string Lease(string name) => $"lease:{name}";

    /// <summary>Short-lived cluster-wide mutex (ClusterMutex).</summary>
    public static string Lock(string name) => $"lock:{name}";

    /// <summary>Lease of a hosted world (only one node may host it).</summary>
    public static string WorldLease(int worldId) => $"world:{worldId}";

    /// <summary>Packets for the players of one node (targeted delivery).</summary>
    public static string NodePackets(string nodeId) => $"node:{nodeId}:packets";

    /// <summary>Session kicks for one node (duplicate login).</summary>
    public static string NodeKicks(string nodeId) => $"node:{nodeId}:kicks";
}
