using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BattlePassPremium;

/// <summary>
/// CLIENT_GAME_PREMIUM_BATTLEPASS_CHANGE_BUFF -> pays BATTLE_PASS_PREMIUM ChangeCost, switches buff
/// -> GAME_CLIENT_PREMIUM_BATTLEPASS_CHANGE_BUFF.
/// </summary>
[Packet(PacketType.ClientGamePremiumBattlepassChangeBuff)]
public sealed class PremiumBattlepassChangeBuffHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_PREMIUM_BATTLEPASS_CHANGE_BUFF>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PREMIUM_BATTLEPASS_CHANGE_BUFF req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag) = await passes.ChangePremiumBuffAsync(characterId, req.PremiumBattlePassId, req.SelectBuffId);

        var reply = new GAME_CLIENT_PREMIUM_BATTLEPASS_CHANGE_BUFF
        {
            Result = result,
            EventId = req.EventId,
            BattlePassId = req.BattlePassId,
            PremiumBattlePassId = req.PremiumBattlePassId,
            ChangeBuffId = result == 0 ? req.SelectBuffId : 0,
        };
        reply.CostInfoList.AddRange(bag.CostInfos);

        await ctx.SendAsync(PacketType.GameClientPremiumBattlepassChangeBuff, reply);
    }
}
