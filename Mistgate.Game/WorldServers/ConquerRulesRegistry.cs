using Mistgate.Config;
using Mistgate.Game.Cluster;
using Mistgate.Game.World;
using Mistgate.GameData;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// Domination (conquer) server table values and population: SYSTEM_DATA_CONQUER_SERVER parameters (entries per round, max
/// players, arrival point) and the players currently playing on ServerConfig.ConquerWorldId.
/// </summary>
public sealed class ConquerRulesRegistry(GameTables data, ServerConfig config, WorldService world, ClusterLoadRegistry load)
{
    private const int DefaultEnterCountPerRound = 1;
    private const int DefaultMaxUsers = 4000;

    /// <summary>SYSTEM_DATA_CONQUER_SERVER value by Parameter name (0 when missing).</summary>
    public long Param(string name)
    {
        var wanted = name.Replace(" ", "");
        var row = data.Table("SYSTEM_DATA_CONQUER_SERVER").Rows
            .FirstOrDefault(r => r["Parameter"].Replace(" ", "") == wanted);

        return row?.Long("OptionValue") ?? 0;
    }

    /// <summary>Domination server entries per round (Conquer_Server_Enter_Count = 1).</summary>
    public int EnterCountPerRound =>
        Param("Conquer_Server_Enter_Count") is > 0 and var count ? (int)count : DefaultEnterCountPerRound;

    /// <summary>Players on the Domination server (SYSTEM_DATA_CONQUER_SERVER.Conquer_Server_Max_Count = 4000).</summary>
    public int MaxUsers => Param("Conquer_Server_Max_Count") is > 0 and var maxUsers ? (int)maxUsers : DefaultMaxUsers;

    /// <summary>Online characters playing on the Domination world (in a cluster: on every node).</summary>
    public int OnlineCount =>
        world.Online.Count(p => p.PlayWorldId == config.ConquerWorldId) + load.RemoteOnline(config.ConquerWorldId);
}
