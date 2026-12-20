using Mistgate.Game.PlayerKill;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>
/// CLIENT_GAME_DEATH_PENALTY_GET_EXP -> GAME_CLIENT_DEATH_PENALTY_GET_EXP: recover lost experience (DEATHPENALTY_EXP
/// rates/costs).
/// </summary>
[Packet(PacketType.ClientGameDeathPenaltyGetExp)]
public sealed class DeathPenaltyGetExpHandler(PlayerKillService playerKill)
    : PacketHandler<CLIENT_GAME_DEATH_PENALTY_GET_EXP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DEATH_PENALTY_GET_EXP req)
    {
        var reply = new GAME_CLIENT_DEATH_PENALTY_GET_EXP
        {
            DeathPenaltyUid = req.DeathPenaltyUid,
            RecoveryType = req.RecoveryType,
        };

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (ulong)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            var recovery = await playerKill.RecoverAsync(characterId, (long)req.DeathPenaltyUid, req.RecoveryType);
            reply.Result = (ulong)recovery.Error;
            reply.AddExp = recovery.AddExp;
            reply.ChangeCostList.AddRange(recovery.Costs);
            reply.DelItemList.AddRange(recovery.Deleted);
        }

        await ctx.SendAsync(PacketType.GameClientDeathPenaltyGetExp, reply);
    }
}
