namespace Mistgate.Game.GuildWars;

/// <summary>What a war monster stands for on the battlefield (GUILD_WAR_MONSTER / GUILD_WAR_OBJECT / the war tables' *MonsterId columns).</summary>
public enum GuildWarObjectiveRole
{
    /// <summary>Sabuk capture monster / siege capture point (CaptureId_SiegeWin): killing it takes the site.</summary>
    Capture = 1,

    /// <summary>Sabuk outpost (OutPostMonsterId): killing it gives the guild a respawn point.</summary>
    Outpost = 2,

    /// <summary>Buff monster / guardian (GuardianMonsterId, GUILD_TOURNAMENT_MONSTER): killing it buffs the killer's guild.</summary>
    Guardian = 3,

    /// <summary>Castle gate (CastleGateId, CastlegateMonsterId*, plunder CastleGateid).</summary>
    Gate = 4,

    /// <summary>Siege gate lever (GateLeverId*).</summary>
    Lever = 5,

    /// <summary>Siege weapon: tower / catapult (SiegeTowerId*, CatapultId*) or plunder trap.</summary>
    Weapon = 6,

    /// <summary>Tournament territory (GUILD_TOURNAMENT_TERRITORY): taken by standing in it / killing its monster.</summary>
    Territory = 7,

    /// <summary>Strong point win target (WinTargetId): its holder at the end occupies the strong point.</summary>
    WinTarget = 8,

    /// <summary>Plunder boss (Bossid) / dark altar monster (Monster_Id).</summary>
    Boss = 9,

    /// <summary>Guild altar / sanctum monster (GUILD_WAR_ALTAR.Altar_MonsterId, GUILD_WAR_SANCTUM.Sanctum_Monsterid): killing it occupies.</summary>
    Altar = 10,
}
