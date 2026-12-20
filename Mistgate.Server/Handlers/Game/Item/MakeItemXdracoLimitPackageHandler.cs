using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MAKE_ITEM_XDRACO_LIMIT_PACKAGE. The generated request message carries no fields in this client build, so the
/// first limited ITEM_XDRACO_MAKE recipe still under its MakeLimitCount is crafted once
/// -> GAME_CLIENT_MAKE_ITEM_XDRACO_LIMIT_PACKAGE.
/// </summary>
[Packet(PacketType.ClientGameMakeItemXdracoLimitPackage)]
public sealed class MakeItemXdracoLimitPackageHandler(MakeService make, ItemOpsService itemOps, GrowthService growth)
    : PacketHandler<CLIENT_GAME_MAKE_ITEM_XDRACO_LIMIT_PACKAGE_INFOS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAKE_ITEM_XDRACO_LIMIT_PACKAGE_INFOS req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var madeCounts = (await growth.ListAsync(characterId, GrowthKind.MakeCount)).ToDictionary(entry => entry.Key);
        var recipe = itemOps.Table("ITEM_XDRACO_MAKE").Rows.FirstOrDefault(row =>
            row.Int("MakeLimitCount") > 0
            && (madeCounts.GetValueOrDefault(row.Int("ItemMakeId"))?.Level ?? 0) < row.Int("MakeLimitCount"));

        var changes = new ItemChanges();
        var outcome = await make.MakeAsync(
            characterId,
            recipe,
            1,
            changes,
            "MaterialItem{0:00}Id",
            "MaterialItem{0:00}Count");
        if (outcome.Result == ItemOpsService.Ok)
        {
            await make.SaveAsync();
        }

        int makeId = recipe?.Int("ItemMakeId") ?? 0;
        var reply = new GAME_CLIENT_MAKE_ITEM_XDRACO_LIMIT_PACKAGE
        {
            Result = outcome.Result,
            MakeitemIndex = makeId,
            MakeitemCount = 1,
            MakeCount = (await growth.FindAsync(characterId, GrowthKind.MakeCount, makeId))?.Level ?? 0,
        };
        reply.MakeResult.AddRange(outcome.Attempts);
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientMakeItemXdracoLimitPackage, reply);
    }
}
