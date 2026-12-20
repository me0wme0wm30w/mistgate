using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BattlePassPremium;

/// <summary>
/// CLIENT_GAME_PREMIUM_BATTLEPASS_INFO_LIST -> GAME_CLIENT_PREMIUM_BATTLEPASS_INFO_LIST: running premium (daily) passes
/// with own step/buff.
/// </summary>
[Packet(PacketType.ClientGamePremiumBattlepassInfoList)]
public sealed class PremiumBattlepassInfoListHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_PREMIUM_BATTLEPASS_INFO_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PREMIUM_BATTLEPASS_INFO_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = new GAME_CLIENT_PREMIUM_BATTLEPASS_INFO_LIST { Result = 0 };
        foreach (var info in passes.PremiumInfos())
        {
            reply.BattlePassInfoList.Add(await passes.PremiumViewAsync(characterId, info));
        }

        await ctx.SendAsync(PacketType.GameClientPremiumBattlepassInfoList, reply);
    }
}
