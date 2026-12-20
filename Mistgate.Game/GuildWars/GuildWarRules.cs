using Mistgate.Game.Combat.Spawning;

namespace Mistgate.Game.GuildWars;

/// <summary>Constants shared by the guild wars.</summary>
public static class GuildWarRules
{
    /// <summary>Sabuk castle dominion (GUILD_WAR_SABUK.R3_WinRewardDominionId / GUILD_DOMINION 1001).</summary>
    public const int SabukDominionId = 1001;

    /// <summary>Tournament skills a guild can set up (GUILD_TOURNAMENT skill slots).</summary>
    public const int MaxTournamentSkills = 4;

    /// <summary>guild_camp_kind: 1 defense, 2 offense (0 = no camp).</summary>
    public const int CampDefense = 1;

    public const int CampOffense = 2;

    /// <summary>Occupation score of a capture / win-target kill (GUILD_WAR_OBJECT.SiegeRankingPoint of the capture objects).</summary>
    public const uint CaptureScore = 50;

    /// <summary>Guild altar / sanctum monster comes back this long after it was taken.</summary>
    public const long FieldOccupyRespawnSeconds = 60;

    /// <summary>A battle objective never respawns on its own (the war respawns / removes it).</summary>
    public static readonly TimeSpan NoRespawn = MonsterSpawnPoint.NoRespawn;

    /// <summary>STAGE types of the war battlefields: 21 siege, 22/23 sabuk, 31 plunder, 40 guild tournament.</summary>
    public static bool IsBattlefieldStageType(string? type) =>
        type is "21" or "22" or "23" or "31" or "40";
}
