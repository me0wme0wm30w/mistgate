using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_PRAY_ITEM {pray_id, material_list}: NPC prayer -> GAME_CLIENT_PRAY_ITEM {pray_result 1 success / 0 fail,
/// pray_info}.
/// </summary>
[Packet(PacketType.ClientGamePrayItem)]
public sealed class PrayItemHandler(PrayService pray, ItemOpsService itemOps) : PacketHandler<CLIENT_GAME_PRAY_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PRAY_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var (result, succeeded, reward) = await pray.PrayAsync(characterId, req.PrayId, req.MaterialList, changes);
        if (result == ItemOpsService.Ok)
        {
            await pray.SaveAsync();
        }

        var reply = new GAME_CLIENT_PRAY_ITEM
        {
            Result = result,
            PrayResult = succeeded ? 1 : 0,
            PrayItemUid = reward is null ? 0 : (ulong)reward.Id,
            PrayInfo = await pray.InfoAsync(characterId, req.PrayId),
        };
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientPrayItem, reply);
    }
}
