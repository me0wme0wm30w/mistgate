using Mistgate.Config;
using Mistgate.GameData;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// Expedition (Server Visit) table values and destination rule: SYSTEM_DATA Server_Visit_* (visitors per world, arrival point),
/// CLASS.ServerVisitLifeCount, the daily window (<see cref="TravelSchedule.Expedition"/>), and which worlds a home world may
/// visit (other open worlds of its region, ServerConfig.ExpeditionAnyWorldOfRegion).
/// </summary>
public sealed class ExpeditionRulesRegistry(GameTables data, ServerConfig config, WorldRegistry worlds)
{
    private const int DefaultMaxUsers = 300;
    private const int DefaultLives = 5;

    private CsvRow? Sys => data.Table("SYSTEM_DATA").Rows.FirstOrDefault();

    /// <summary>Expedition visitors per world (SYSTEM_DATA.Server_Visit_Max_Count = 300).</summary>
    public int MaxUsers => Sys?.Int("Server_Visit_Max_Count") is > 0 and var maxUsers ? maxUsers : DefaultMaxUsers;

    /// <summary>SYSTEM_DATA.Server_Visit_Arrival_Warp_locationID: where visitors arrive (WARP_LOCATION).</summary>
    public int ArrivalWarpLocationId => Sys?.Int("Server_Visit_Arrival_Warp_locationID") ?? 0;

    /// <summary>SYSTEM_DATA.Server_Visit_Arrival_Stage: the arrival stage when the warp location is missing.</summary>
    public int ArrivalStageId => Sys?.Int("Server_Visit_Arrival_Stage") ?? 0;

    /// <summary>Expedition lives: CLASS.ServerVisitLifeCount (5).</summary>
    public int LivesFor(int classId)
    {
        var classes = data.Table("CLASS");

        if (classes.Find("ClassId", classId)?.Int("ServerVisitLifeCount") is > 0 and var classLives)
        {
            return classLives;
        }

        return classes.Rows.FirstOrDefault()?.Int("ServerVisitLifeCount") is > 0 and var firstClassLives
            ? firstClassLives
            : DefaultLives;
    }

    public TravelWindow Window => TravelSchedule.Expedition(config, data, UnixTime.Now);

    /// <summary>Destinations: other open worlds of the home world's region (ServerConfig.ExpeditionAnyWorldOfRegion).</summary>
    public bool IsDestination(int homeWorld, int target) =>
        target != homeWorld
        && worlds.Find(target) is { Open: true }
        && (!config.ExpeditionAnyWorldOfRegion || worlds.SameRegion(homeWorld, target));
}
