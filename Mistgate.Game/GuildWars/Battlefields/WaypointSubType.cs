namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>
/// WAYPOINT_&lt;stage&gt;.WaypointSubType of the war map markers, on rows
/// of WayPointType 13 (COMPETE) or 9 (PLUNDER). Their Location is where the objective stands.
/// </summary>
public enum WaypointSubType
{
    WarGate = 11,

    /// <summary>Plunder boss (WAYPOINT_3010 20001202, GUILD_WAR_PLUNDER.Bossid).</summary>
    WarBoss = 12,
    WarTrap = 13,

    /// <summary>Guild sanctum (GUILD_WAR_SANCTUM.Sanctum_Monsterid).</summary>
    Sanctuary = 31,

    /// <summary>Strong point win target (GUILD_WAR_STRONG_POINT.WinTargetId).</summary>
    Monolith = 32,

    /// <summary>Dark altar (DARKALTAR.Monster_Id).</summary>
    AltarOfDarkness = 33,
    SabukWarGate = 34,

    /// <summary>Sabuk buff monster (GUILD_WAR_SABUK_ROUND.GuardianMonsterId).</summary>
    SabukWarBoss = 35,

    /// <summary>Sabuk outpost (OutPostMonsterId / R3Camp0N_OutPostMonsterId).</summary>
    SabukWarOutpost = 36,

    /// <summary>Sabuk capture monster (GUILD_WAR_SABUK_ROUND.CaptureMonsterId).</summary>
    SabukWarCapture = 37,

    /// <summary>Guild altar (GUILD_WAR_ALTAR.Altar_MonsterId).</summary>
    BlackDragonAltar = 41,
}
