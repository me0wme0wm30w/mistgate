using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars;

/// <summary>Per-war error codes of the shared entry / board paths.</summary>
public static class GuildWarErrors
{
    public static PacketError NotOpen(GuildWarKind kind) => kind switch
    {
        GuildWarKind.Tournament => PacketError.GuildTournamentWarpFailGuildTournamentStatus,
        GuildWarKind.Sabuk => PacketError.SabukWarpFailSabukStatus,
        GuildWarKind.Siege => PacketError.WarpFailSiegeTime,
        GuildWarKind.Plunder => PacketError.WarpFailPlunderStatus,
        _ => PacketError.WarpNotOpenTime,
    };

    public static PacketError NotSelected(GuildWarKind kind) => kind switch
    {
        GuildWarKind.Tournament => PacketError.GuildTournamentFailByInvalidReqOnlyMatchGuild,
        GuildWarKind.Sabuk => PacketError.SabukFailByInvalidReqOnlySelectedGuild,
        GuildWarKind.Siege => PacketError.SiegeZoneEnterFailByNotBattleGuild,
        GuildWarKind.Plunder => PacketError.PlunderZoneEnterFailByGuildRanking,
        _ => PacketError.WarpNotOpenTime,
    };

    public static PacketError NotMember(GuildWarKind kind) =>
        kind == GuildWarKind.Siege ? PacketError.SiegeErrorNotGuildMember : PacketError.GuildNotMember;

    public static PacketError NotBattleField(GuildWarKind? kind) => kind switch
    {
        GuildWarKind.Tournament => PacketError.GuildTournamentErrorNotGuildTournamentBattleField,
        GuildWarKind.Sabuk => PacketError.SabukErrorNotSabukBattleField,
        GuildWarKind.Plunder => PacketError.PlunderErrorNotPlunderBattleField,
        _ => PacketError.SiegeErrorNotSiegeBattleField,
    };
}
