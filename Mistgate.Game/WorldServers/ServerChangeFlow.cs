namespace Mistgate.Game.WorldServers;

/// <summary>
/// SERVER_CHANGE_CONDITION / SERVER_CHANGE_COST .ChangeCondtionType: which world-travel feature a condition/cost row
/// belongs to (titles from SERVER_CHANGE_UI / STRING: 2100007 "Wayfarer Travel", 2100010 "Expedition", 2100126
/// "Domination Server"). 4/5 (power-score limited / NFT re-seal moves) are not offered by this server.
/// </summary>
public enum ServerChangeFlow
{
    /// <summary>Wayfarer Travel: the character settles on another world for good (cost: Wayfarer Travel Pass).</summary>
    Transfer = 1,

    /// <summary>Expedition (Server Visit): a timed visit of another world of the region (cost: Expedition Participation Ticket).</summary>
    Expedition = 2,

    /// <summary>Domination Server (conquer server): the cross-server world, entered once per round.</summary>
    Conquer = 6,
}
