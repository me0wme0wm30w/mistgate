using Mistgate.Game;
using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BattlePassPremium;

/// <summary>
/// CLIENT_GAME_PREMIUM_BATTLEPASS_SELECT_BUFF_FROM_BUY -> activates the premium pass (free) with the chosen buff
/// -> GAME_CLIENT_PREMIUM_BATTLEPASS_SELECT_BUFF_FROM_BUY.
/// </summary>
[Packet(PacketType.ClientGamePremiumBattlepassSelectBuffFromBuy)]
public sealed class PremiumBattlepassSelectBuffFromBuyHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_PREMIUM_BATTLEPASS_SELECT_BUFF_FROM_BUY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PREMIUM_BATTLEPASS_SELECT_BUFF_FROM_BUY req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, pass) = await passes.ActivatePremiumAsync(characterId, req.PremiumBattlePassId, req.SelectBuffId);

        var reply = new GAME_CLIENT_PREMIUM_BATTLEPASS_SELECT_BUFF_FROM_BUY
        {
            Result = result,
            EventId = req.EventId,
            BattlePassId = req.BattlePassId,
            PremiumBattlePassId = req.PremiumBattlePassId,
            SelectedBuffId = (int)(pass?.Value2 ?? 0),
            NextDailyRewardTime = (ulong)UnixTime.Now,
            PremiumPassEndTime = (ulong)(pass?.Time ?? 0),
        };

        await ctx.SendAsync(PacketType.GameClientPremiumBattlepassSelectBuffFromBuy, reply);
    }
}
