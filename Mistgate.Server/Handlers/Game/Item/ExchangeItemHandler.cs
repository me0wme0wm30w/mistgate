using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_EXCHANGE_ITEM {makeitem_index, makeitem_count}: NPC exchange recipe (ITEM_MAKE row)
/// -> GAME_CLIENT_EXCHANGE_ITEM.
/// </summary>
[Packet(PacketType.ClientGameExchangeItem)]
public sealed class ExchangeItemHandler(MakeService make, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_EXCHANGE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EXCHANGE_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var outcome = await make.ExchangeAsync(characterId, make.Recipe(req.MakeitemIndex), req.MakeitemCount, changes);
        if (outcome.Result == ItemOpsService.Ok)
        {
            await make.SaveAsync();
        }

        var reply = new GAME_CLIENT_EXCHANGE_ITEM
        {
            Result = outcome.Result,
            MakeitemIndex = req.MakeitemIndex,
            MakeitemCount = req.MakeitemCount,
        };
        reply.MakeResult.AddRange(outcome.Attempts);
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientExchangeItem, reply);
    }
}
