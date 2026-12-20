namespace Mistgate.Config;

/// <summary>
/// One world (game server) served by this process (ServerConfig.Worlds). All worlds share the Front and Gateway ports;
/// zones, world chat, rankings and clans are kept per world. Flags map onto the server list entry (WORLD_INFO).
/// </summary>
public sealed class WorldSettings
{
    /// <summary>Id of the only world when ServerConfig.Worlds is empty.</summary>
    public const int DefaultId = 1;

    /// <summary>Name of the only world when ServerConfig.Worlds is empty.</summary>
    public const string DefaultName = "Private";

    /// <summary>World id (WORLD_INFO.index, character WorldId). Must be 1..999 and unique.</summary>
    public int Id { get; set; }

    /// <summary>Name shown in the server list (official style "ASIA011", "EU021"...).</summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// Region tag the world belongs to (one of ServerConfig.Regions, e.g. "EU1"; empty = the first of them). Server
    /// transfer / expedition stay inside one region.
    /// </summary>
    public string Region { get; set; } = "";

    /// <summary>
    /// Numeric region id sent in the server change info (0 = derived from the position of Region in
    /// ServerConfig.Regions + 1).
    /// </summary>
    public int RegionId { get; set; }

    /// <summary>Open for play (WORLD_INFO.state 2 = open; closed worlds show "Under maintenance").</summary>
    public bool Open { get; set; } = true;

    /// <summary>"Recommended" badge in the server list.</summary>
    public bool Recommend { get; set; }

    /// <summary>"New" badge in the server list.</summary>
    public bool New { get; set; }

    /// <summary>New characters may be created here (WORLD_INFO.character_create).</summary>
    public bool CharacterCreate { get; set; } = true;

    /// <summary>Accepts characters by server transfer (Wayfarer Travel).</summary>
    public bool TransferTarget { get; set; } = true;

    /// <summary>Non-PK world flag (WORLD_INFO.non_pk_server).</summary>
    public bool NonPlayerKill { get; set; }

    /// <summary>Gateway host for this world; empty = ServerConfig.PublicHost.</summary>
    public string Host { get; set; } = "";

    /// <summary>Gateway port for this world; 0 = ServerConfig.GatewayPort (all worlds on one port).</summary>
    public int Port { get; set; }
}
