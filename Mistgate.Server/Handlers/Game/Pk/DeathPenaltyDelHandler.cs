using Mistgate.Game.PlayerKill;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>
/// CLIENT_GAME_DEATH_PENALTY_DEL -> GAME_CLIENT_DEATH_PENALTY_DEL: discard a death penalty entry (uid 0 in the reply
/// when it did not exist).
/// </summary>
[Packet(PacketType.ClientGameDeathPenaltyDel)]
public sealed class DeathPenaltyDelHandler(PlayerKillService playerKill) : PacketHandler<CLIENT_GAME_DEATH_PENALTY_DEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DEATH_PENALTY_DEL req)
    {
        var deleted = ctx.Session.CharacterId is { } characterId
            && await playerKill.DeletePenaltyAsync(characterId, (long)req.DeathPenaltyUid);

        var reply = new GAME_CLIENT_DEATH_PENALTY_DEL { DeathPenaltyUid = deleted ? req.DeathPenaltyUid : 0 };
        await ctx.SendAsync(PacketType.GameClientDeathPenaltyDel, reply);
    }
}
