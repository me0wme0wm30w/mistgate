using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>Siege towers and catapults the attackers can buy: where each stands and how a failed purchase is reported.</summary>
internal static class SiegeWeapons
{
    private const int SlotsPerKind = 4;

    private static readonly string[] ColumnPrefixes = ["SiegeTowerId0", "CatapultId0"];

    /// <summary>Where a bought siege weapon stands, from its tower or catapult slot; null when there is none.</summary>
    public static MonsterSpawnPoint? Slot(CsvRow siege, int monsterTid)
    {
        foreach (var prefix in ColumnPrefixes)
        {
            for (var slot = 1; slot <= SlotsPerKind; slot++)
            {
                if (siege.Int($"{prefix}{slot}") != monsterTid)
                {
                    continue;
                }

                var spot = GuildWarSpots.Xyz(siege[$"{prefix}{slot}_EffectLocation"]);
                if (GuildWarSpots.IsZero(spot))
                {
                    continue;
                }

                var yaw = siege.Float($"{prefix}{slot}_EffectRotationYaw");

                return GuildWarSpots.Point(siege.Int("Siege_StageId"), monsterTid, spot[0], spot[1], spot[2], yaw);
            }
        }

        return null;
    }

    public static PacketError ToPacketError(GuildWarPurchaseError error) => error switch
    {
        GuildWarPurchaseError.None => PacketError.None,
        GuildWarPurchaseError.AlreadyExists => PacketError.SiegeErrorWeaponBuyAlreadyExist,
        GuildWarPurchaseError.Processing => PacketError.SiegeErrorWeaponBuyProcessing,
        GuildWarPurchaseError.Cooldown => PacketError.SiegeErrorWeaponBuyReproductionCooltime,
        GuildWarPurchaseError.BattleEnding => PacketError.SiegeErrorWeaponBuyBattleEndTime,
        _ => PacketError.SiegeErrorWeaponBuyInvalidReq,
    };
}
