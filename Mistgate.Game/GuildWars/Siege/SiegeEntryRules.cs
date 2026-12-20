using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>
/// CLIENT_GAME_ENTER_OCCUPATION_BATTLE_FIELD {occupation_id} (60235) is the castle siege entry: the client sends it from the
/// siege popup's enter button, which is only shown at siege status 5 (ready) and 6 (battle). The popup also tells the
/// player that entry closes in the battle's last 10 minutes.
/// </summary>
public static class SiegeEntryRules
{
    /// <summary>No entry in the battle's last 10 minutes (as the siege popup tells the player).</summary>
    public const long LastEntrySeconds = 600;

    /// <summary>The GUILD_WAR_SIEGE row of an occupation_id: most likely the SiegeId (10101); the siege stage id (101) is accepted too.</summary>
    public static CsvRow? Resolve(GameTables data, uint occupationId)
    {
        var sieges = data.Table("GUILD_WAR_SIEGE");

        return sieges.Find("SiegeId", occupationId) ?? sieges.Find("Siege_StageId", occupationId);
    }

    /// <summary>May the siege battlefield be entered now? None, or WARP_FAIL_SIEGE_TIME outside status 5/6 and in the last 10 minutes.</summary>
    public static PacketError Check(GuildWarSegment segment, long now)
    {
        var status = GuildWarStatus.Of(segment);
        if (status is not (GuildWarStatus.SiegeReady or GuildWarStatus.SiegeBattle))
        {
            return PacketError.WarpFailSiegeTime;
        }

        if (status == GuildWarStatus.SiegeBattle && segment.BattleEnd - now < LastEntrySeconds)
        {
            return PacketError.WarpFailSiegeTime;
        }

        return PacketError.None;
    }
}
