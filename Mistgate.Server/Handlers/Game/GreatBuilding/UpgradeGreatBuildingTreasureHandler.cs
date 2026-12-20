using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GreatBuilding;

/// <summary>
/// CLIENT_GAME_UPGRADE_GREAT_BUILDING_TREASURE (60583) -> GAME_CLIENT_UPGRADE_GREAT_BUILDING_TREASURE. Turn a treasure
/// item into the product of the ITEM_MAKE recipe the request names, paying the recipe's materials and cost
/// (<see cref="GreatBuildingTreasureService"/>).
/// </summary>
[Packet(PacketType.ClientGameUpgradeGreatBuildingTreasure)]
public sealed class UpgradeGreatBuildingTreasureHandler(GreatBuildingTreasureService treasures, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_UPGRADE_GREAT_BUILDING_TREASURE>
{
    private const int UpgradeSuccess = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_GREAT_BUILDING_TREASURE req)
    {
        var reply = new GAME_CLIENT_UPGRADE_GREAT_BUILDING_TREASURE();

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.GreatBuildingNotFoundTableData;
        }
        else if (await treasures.UpgradeAsync(characterId, req) is var (result, changes, reward) && result != ItemOpsService.Ok)
        {
            reply.Result = result;
        }
        else
        {
            await itemOps.SaveAsync();

            reply.UpgradeResult = UpgradeSuccess;
            reply.MaterialItem.AddRange(changes.Stacks);
            reply.CostInfo.AddRange(changes.Costs);
            if (reward is not null)
            {
                reply.UpgradeItem.Add(InventoryService.View(reward));
            }
        }

        await ctx.SendAsync(PacketType.GameClientUpgradeGreatBuildingTreasure, reply);
    }
}
