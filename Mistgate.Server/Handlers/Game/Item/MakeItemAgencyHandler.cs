using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MAKE_ITEM_AGENCY: limited crafting (ITEM_MAKE recipe + ITEM_MAKE_AGENCY limits MakeTryLimitCount /
/// MakeSuccessLimitCount) -> GAME_CLIENT_MAKE_ITEM_AGENCY with the per-character counters.
/// </summary>
[Packet(PacketType.ClientGameMakeItemAgency)]
public sealed class MakeItemAgencyHandler(MakeService make, ItemOpsService itemOps, GrowthService growth)
    : PacketHandler<CLIENT_GAME_MAKE_ITEM_AGENCY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAKE_ITEM_AGENCY req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var agency = itemOps.Table("ITEM_MAKE_AGENCY").Find("ItemMakeId", req.MakeitemIndex);

        // The counter keeps successful makes in Level and attempts in Exp.
        var counter = await growth.GetAsync(characterId, GrowthKind.MakeCount, req.MakeitemIndex);
        var reply = new GAME_CLIENT_MAKE_ITEM_AGENCY
        {
            MakeitemIndex = req.MakeitemIndex,
            MakeitemCount = req.MakeitemCount,
        };

        int tryLimit = agency?.Int("MakeTryLimitCount") ?? 0;
        int successLimit = agency?.Int("MakeSuccessLimitCount") ?? 0;
        bool tryLimitReached = tryLimit > 0 && counter.Exp + Math.Max(1, req.MakeitemCount) > tryLimit;
        bool successLimitReached = successLimit > 0 && counter.Level >= successLimit;
        var changes = new ItemChanges();

        if (agency is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (tryLimitReached || successLimitReached)
        {
            reply.Result = ItemOpsService.ErrMax;
        }
        else
        {
            var outcome = await make.MakeAsync(characterId, make.Recipe(req.MakeitemIndex), req.MakeitemCount, changes);
            reply.Result = outcome.Result;
            reply.MakeResult.AddRange(outcome.Attempts);

            if (outcome.Result == ItemOpsService.Ok)
            {
                await make.SaveAsync();

                var failRewards = new _is_fail_reward();
                failRewards.IsRewards.AddRange(outcome.Attempts.Select(attempt => attempt == 0));
                reply.IsFailRewards.Add(failRewards);
            }
        }

        reply.MakeCount = counter.Level;
        reply.TryMakeCount = (int)counter.Exp;
        reply.WorldMakeCount = counter.Level;
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientMakeItemAgency, reply);
    }
}
