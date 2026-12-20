using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MAKE_ITEM_XDRACO {makeitem_index, makeitem_count}: craft from ITEM_XDRACO_MAKE
/// -> GAME_CLIENT_MAKE_ITEM_XDRACO.
/// </summary>
[Packet(PacketType.ClientGameMakeItemXdraco)]
public sealed class MakeItemXdracoHandler(MakeService make, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_MAKE_ITEM_XDRACO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAKE_ITEM_XDRACO req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var outcome = await make.MakeAsync(
            characterId,
            make.XdracoRecipe(req.MakeitemIndex),
            req.MakeitemCount,
            changes,
            "MaterialItem{0:00}Id",
            "MaterialItem{0:00}Count");
        if (outcome.Result == ItemOpsService.Ok)
        {
            await make.SaveAsync();
        }

        var reply = new GAME_CLIENT_MAKE_ITEM_XDRACO
        {
            Result = outcome.Result,
            MakeitemIndex = req.MakeitemIndex,
            MakeitemCount = req.MakeitemCount,
        };
        reply.MakeResult.AddRange(outcome.Attempts);
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientMakeItemXdraco, reply);
    }
}
