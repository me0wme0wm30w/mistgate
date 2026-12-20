using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_PRAY_ITEM_BONUS {pray_id}: claim the bonus reward once BonusNeedPoint fail points are collected
/// -> GAME_CLIENT_PRAY_ITEM_BONUS.
/// </summary>
[Packet(PacketType.ClientGamePrayItemBonus)]
public sealed class PrayItemBonusHandler(PrayService pray, ItemOpsService itemOps) : PacketHandler<CLIENT_GAME_PRAY_ITEM_BONUS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PRAY_ITEM_BONUS req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var (result, reward) = await pray.BonusAsync(characterId, req.PrayId, changes);
        if (result == ItemOpsService.Ok)
        {
            await pray.SaveAsync();
        }

        var reply = new GAME_CLIENT_PRAY_ITEM_BONUS
        {
            Result = result,
            PrayItemUid = reward is null ? 0 : (ulong)reward.Id,
            PrayInfo = await pray.InfoAsync(characterId, req.PrayId),
        };
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientPrayItemBonus, reply);
    }
}
