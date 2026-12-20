using Mistgate.Game.CompetitiveRaids;
using Mistgate.Game.Duel;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using WorldZone = Mistgate.Game.World.Zone;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>
/// CLIENT_GAME_PK_MODE -> GAME_CLIENT_PK_MODE: change PK mode (PK_MODE, HUD-selectable modes only; not while dueling,
/// nor where the content forces one; a Competitive Raid answers its own notice, "PK mode cannot be changed in Competitive
/// Raid").
/// </summary>
[Packet(PacketType.ClientGamePkMode)]
public sealed class PkModeHandler(
    PlayerKillService playerKill,
    DuelRegistry duels,
    WorldService world,
    PvpRulesService pvp,
    CompeteRaidRegistry competeRaids)
    : PacketHandler<_packet_c_pk_mode>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_pk_mode req)
    {
        var reply = new GAME_CLIENT_PK_MODE { PkMode = req.PkMode };

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else if (duels.InDuel(characterId))
        {
            reply.Result = (uint)PacketError.PkNotChangeDuel;
        }
        else if (world.Find(characterId) is { } player
                 && world.ZoneOf(player) is { } zone
                 && pvp.ForcedMode(zone, player) is { } forced)
        {
            reply.Result = (uint)ForcedModeError(zone, characterId);
            reply.PkMode = forced;
        }
        else
        {
            reply.Result = (uint)await playerKill.SetModeAsync(characterId, req.PkMode);
        }

        await ctx.SendAsync(PacketType.GameClientPkMode, reply);
    }

    private PacketError ForcedModeError(WorldZone zone, long characterId)
    {
        // the Arena's own code has no entry in the error table; the generic one does
        return competeRaids.Fights(zone, characterId)
            ? PacketError.CompeteDungeonErrorPkModeNotChange
            : PacketError.PkNotChangePkMode;
    }
}
