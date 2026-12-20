using Mistgate.Game.Bosses;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.WorldEvent;

/// <summary>
/// CLIENT_GAME_BOSS_DROP_ITEM_LIST -> GAME_CLIENT_BOSS_DROP_ITEM_LIST: the last boss kill in the player's zone, each
/// rank with what it received (parties as groups of their members); only the player's own entry without one.
/// </summary>
[Packet(PacketType.ClientGameBossDropItemList)]
public sealed class BossDropItemListHandler(BossRewardService bossRewards) : PacketHandler<CLIENT_GAME_BOSS_DROP_ITEM_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BOSS_DROP_ITEM_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        await ctx.SendAsync(PacketType.GameClientBossDropItemList, bossRewards.DropList(characterId));
    }
}
