using Mistgate.Game.Arena;
using Mistgate.Game.CompetitiveRaids;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Duel;
using Mistgate.Game.GuildWars;
using Mistgate.Game.World;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// Fights whose rules replace the PK modes: duel opponents may hit each other once the duel's start countdown is over (not
/// before); Dead Valley fighters may hit the
/// other teams' fighters and no one else; on a guild war battlefield during the battle guilds of different camps (any
/// other guild in a free-for-all) may fight and a guild never hits itself, while an instanced battlefield outside the
/// battle allows no fight at all; in an Arena match standing fighters of opposite teams fight during a round's fight
/// (<see cref="ArenaMatchRegistry"/>), in a Competitive Raid raiders of opposite teams while the raid is contested
/// (<see cref="CompeteRaidRegistry"/>), and nobody else. Every such hit is free of alignment consequences. Null: no
/// arena rule applies. These fights also force their PK mode on the fighters (<see cref="ForcedMode"/>).
/// </summary>
public sealed class PvpArenaRegistry(
    DuelRegistry duels,
    DeadValleyBattleRegistry deadValley,
    GuildWarRegistry wars,
    ArenaMatchRegistry arenaMatches,
    CompeteRaidRegistry competeRaids)
{
    public PvpHitKind? Decide(Zone zone, PlayerEntity attacker, PlayerEntity target, long attackerGuild, long targetGuild)
    {
        if (arenaMatches.Decide(zone, attacker.CharacterId, target.CharacterId) is { } arenaRule)
        {
            return arenaRule;
        }

        if (competeRaids.Decide(zone, attacker.CharacterId, target.CharacterId) is { } raidRule)
        {
            return raidRule;
        }

        if (duels.Find(attacker.CharacterId) is { } duel && duel.OpponentOf(attacker.CharacterId) == target.CharacterId)
        {
            return duel.Fighting(DateTime.UtcNow) ? PvpHitKind.Free : PvpHitKind.Denied;
        }

        var attackerFighter = deadValley.Fighter(attacker.CharacterId);
        var targetFighter = deadValley.Fighter(target.CharacterId);
        if (attackerFighter is not null || targetFighter is not null)
        {
            var enemies = attackerFighter is not null && targetFighter is not null && attackerFighter.Team != targetFighter.Team;

            return enemies ? PvpHitKind.Free : PvpHitKind.Denied;
        }

        return wars.BattleIn(zone.Uid) is { } battle ? Battlefield(battle, attackerGuild, targetGuild) : null;
    }

    /// <summary>The PK mode the fight forces on the player (<see cref="PkModes"/>), or null outside such fights.</summary>
    public int? ForcedMode(Zone zone, long characterId)
    {
        if (duels.InDuel(characterId))
        {
            return PkModes.Duel;
        }

        var teamMatch = deadValley.Fighter(characterId) is not null
            || arenaMatches.Fights(zone, characterId)
            || competeRaids.Fights(zone, characterId);
        if (teamMatch)
        {
            return PkModes.Match;
        }

        return wars.BattleIn(zone.Uid) is { Fighting: true } battle
            ? battle.Kind switch
            {
                GuildWarKind.Tournament => PkModes.Match,
                GuildWarKind.Siege => PkModes.Offense,
                _ => PkModes.Base,
            }
            : null;
    }

    private static PvpHitKind? Battlefield(GuildWarBattle battle, long attackerGuild, long targetGuild)
    {
        if (!battle.Fighting)
        {
            return battle.Instanced ? PvpHitKind.Denied : null;
        }

        // a guildless player on a shared field battlefield plays by the field's rules
        if (attackerGuild == 0 || targetGuild == 0)
        {
            return battle.Instanced ? PvpHitKind.Denied : null;
        }

        if (attackerGuild == targetGuild)
        {
            return PvpHitKind.Denied;
        }

        var attackerCamp = battle.CampOf(attackerGuild);
        var targetCamp = battle.CampOf(targetGuild);
        var sameCamp = attackerCamp != 0 && attackerCamp == targetCamp;

        return sameCamp ? PvpHitKind.Denied : PvpHitKind.Free;
    }
}
