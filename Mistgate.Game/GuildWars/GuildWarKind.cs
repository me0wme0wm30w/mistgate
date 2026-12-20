namespace Mistgate.Game.GuildWars;

/// <summary>The scheduled guild wars (each with its own client table and wire status, see <see cref="GuildWarStatus"/>).</summary>
public enum GuildWarKind
{
    /// <summary>Guild tournament (GUILD_TOURNAMENT_INFO / _ROUND): application, bracket, 5 knockout rounds on stage 201700010.</summary>
    Tournament = 1,

    /// <summary>Sabuk castle (GUILD_WAR_SABUK / _ROUND): R1 8 fields, R2 4 fields, R3 the castle; winner owns dominion 1001.</summary>
    Sabuk = 2,

    /// <summary>Castle siege (GUILD_WAR_SIEGE): auction of the attack right, then defender vs top bidder on stage 101.</summary>
    Siege = 3,

    /// <summary>Strong points (GUILD_WAR_STRONG_POINT): weekly unprotected window on the field stage; hold the win target.</summary>
    StrongPoint = 4,

    /// <summary>Plunder (GUILD_WAR_PLUNDER): ranked guilds raid the defender's darksteel on stage 3010.</summary>
    Plunder = 5,

    /// <summary>Dark altars (DARKALTAR): weekly altar battle on the strong point stages.</summary>
    DarkAltar = 6,
}
