using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MAKE_ITEM {makeitem_index, makeitem_count}: craft from ITEM_MAKE -> GAME_CLIENT_MAKE_ITEM.
/// </summary>
[Packet(PacketType.ClientGameMakeItem)]
public sealed class MakeItemHandler(MakeService make, ItemOpsService itemOps) : PacketHandler<CLIENT_GAME_MAKE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAKE_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var failRewards = new List<_reward>();

        var recipe = make.Recipe(req.MakeitemIndex);
        var outcome = await make.MakeAsync(characterId, recipe, req.MakeitemCount, changes, failRewards: failRewards);
        if (outcome.Result == ItemOpsService.Ok)
        {
            await make.SaveAsync();
        }

        var reply = new GAME_CLIENT_MAKE_ITEM
        {
            Result = outcome.Result,
            MakeitemIndex = req.MakeitemIndex,
            MakeitemCount = req.MakeitemCount,
        };
        reply.MakeResult.AddRange(outcome.Attempts);
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));
        reply.FailRewardList.AddRange(failRewards);

        await ctx.SendAsync(PacketType.GameClientMakeItem, reply);
    }
}
