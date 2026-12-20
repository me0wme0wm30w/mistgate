using Mistgate.Game.GuildWars.Siege;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWarSiege;

/// <summary>
/// CLIENT_GAME_REQ_SIEGE_WEAPON_BUY {buy_monster_tid} -> GAME_CLIENT_ACK_SIEGE_WEAPON_BUY {result,
/// reproduction_remain_second}: the attackers buy a siege tower / catapult with guild funds
/// (SiegeWarService.BuyWeaponAsync); the battlefield gets GAME_CLIENT_NTF_SIEGE_WEAPON_BUY.
/// </summary>
[Packet(PacketType.ClientGameReqSiegeWeaponBuy)]
public sealed class ReqSiegeWeaponBuyHandler(SiegeWarService siegeWar) : PacketHandler<CLIENT_GAME_REQ_SIEGE_WEAPON_BUY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_SIEGE_WEAPON_BUY req)
    {
        var (error, reproductionRemain) = ctx.Session.CharacterId is { } characterId
            ? await siegeWar.BuyWeaponAsync(characterId, req.BuyMonsterTid)
            : (PacketError.CommonNotExistsCharacter, 0);

        await ctx.SendAsync(PacketType.GameClientAckSiegeWeaponBuy, new GAME_CLIENT_ACK_SIEGE_WEAPON_BUY
        {
            Result = (uint)error,
            ReproductionRemainSecond = reproductionRemain,
        });
    }
}
