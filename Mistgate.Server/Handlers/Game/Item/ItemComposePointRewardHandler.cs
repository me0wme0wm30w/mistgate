using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_ITEM_COMPOSE_POINT_REWARD {fail_type_list}: trade accumulated compose fail points (threshold
/// ITEM_MATERIAL_COMPOSE.FailPointReward, default 100) for a success-list reward -> GAME_CLIENT_ITEM_COMPOSE_POINT_REWARD.
/// </summary>
[Packet(PacketType.ClientGameItemComposePointReward)]
public sealed class ItemComposePointRewardHandler(ComposeService compose, GrowthService growth, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_ITEM_COMPOSE_POINT_REWARD>
{
    public const int DefaultPointCost = 100;

    private const int MaxClassId = 8;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_COMPOSE_POINT_REWARD req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var character = await itemOps.CharacterAsync(characterId);
        var changes = new ItemChanges();
        var reply = new GAME_CLIENT_ITEM_COMPOSE_POINT_REWARD { Result = ItemOpsService.ErrState };

        foreach (int failType in req.FailTypeList.Distinct())
        {
            var failPoints = await growth.FindAsync(characterId, GrowthKind.ComposeFail, failType);
            var recipe = compose.PointRecipe(failType);
            int pointCost = recipe?.Int("FailPointReward") is > 0 and var tableCost ? tableCost : DefaultPointCost;
            if (failPoints is null || failPoints.Exp < pointCost || recipe is null)
            {
                continue;
            }

            failPoints.Exp -= pointCost;

            int classId = Math.Clamp(character?.ClassId ?? 1, 1, MaxClassId);
            int rewardList = recipe.Int($"SuccessComposeListID{classId}") is > 0 and var classList
                ? classList
                : recipe.Int("SuccessComposeListID1");
            var reward = await compose.RewardAsync(characterId, rewardList, changes);

            reply.Result = ItemOpsService.Ok;
            reply.CompseResultData.Add(new _compose_result_data
            {
                CompseResult = 1,
                CompseItemData = reward ?? new _simple_item_info(),
                CurrentFailData = new _compose_fail_data
                {
                    FailPointType = failType,
                    CorrentFailPoint = (int)failPoints.Exp,
                },
            });
        }

        if (reply.Result == ItemOpsService.Ok)
        {
            await compose.SaveAsync();
        }

        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientItemComposePointReward, reply);
    }
}
