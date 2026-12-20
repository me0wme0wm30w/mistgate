using Mistgate.Game.GuildWars.Plunder;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWarPlunder;

/// <summary>
/// CLIENT_GAME_REQ_PLUNDER_TRAP_BUY {buy_monster_tid} -> GAME_CLIENT_ACK_PLUNDER_TRAP_BUY: the defenders buy a trap
/// (PlunderWarService.BuyTrapAsync); the battlefield gets GAME_CLIENT_NTF_PLUNDER_TRAP_BUY.
/// </summary>
[Packet(PacketType.ClientGameReqPlunderTrapBuy)]
public sealed class ReqPlunderTrapBuyHandler(PlunderWarService plunder)
    : PacketHandler<CLIENT_GAME_REQ_PLUNDER_TRAP_BUY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_PLUNDER_TRAP_BUY req)
    {
        var (error, possibleRemain, reproductionRemain) = ctx.Session.CharacterId is { } characterId
            ? await plunder.BuyTrapAsync(characterId, req.BuyMonsterTid)
            : (PacketError.CommonNotExistsCharacter, 0, 0);

        await ctx.SendAsync(PacketType.GameClientAckPlunderTrapBuy, new GAME_CLIENT_ACK_PLUNDER_TRAP_BUY
        {
            Result = (uint)error,
            TrapPossibleRemainSecond = possibleRemain,
            ReproductionRemainSecond = reproductionRemain,
        });
    }
}
