using Mistgate.Game.PlayerKill;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>
/// CLIENT_GAME_PK_OFFER_A_REWARD {event_time, target_uid, reward_cost}: put a bounty (in the wanted prize currency of
/// PK_SYSTEM) on the killer of a PK history event, within PK_SYSTEM.AdditionActionAbleTime of the event. Answered with
/// GAME_CLIENT_PK_WANTED_REGISTER.
/// </summary>
[Packet(PacketType.ClientGamePkOfferAReward)]
public sealed class PkOfferARewardHandler(
    PlayerKillService playerKill,
    WantedBountyService bounties,
    WantedRulesRegistry wantedRules)
    : PacketHandler<CLIENT_GAME_PK_OFFER_A_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PK_OFFER_A_REWARD req)
    {
        var reply = new GAME_CLIENT_PK_WANTED_REGISTER();

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else if (await playerKill.EventAsync(characterId, req.EventTime, req.TargetUid) is not { } pkEvent)
        {
            reply.Result = (uint)PacketError.PkInvalidTargetCharacter;
        }
        else if (!wantedRules.ActionOpen(pkEvent.At, DateTime.UtcNow))
        {
            reply.Result = (uint)PacketError.PkWantedNotRegisterUser;
        }
        else
        {
            var registration = await bounties.RegisterAsync(
                characterId,
                (long)req.TargetUid,
                wantedRules.PrizeType,
                (long)req.RewardCost);

            reply.Result = (uint)registration.Error;
            reply.Nickname = registration.Nickname;
            reply.Newregistered = registration.New ? 1u : 0u;
            reply.ChangeCostList.AddRange(registration.Costs);
        }

        await ctx.SendAsync(PacketType.GameClientPkWantedRegister, reply);
    }
}
