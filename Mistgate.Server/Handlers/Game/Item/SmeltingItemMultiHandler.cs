using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_SMELTING_ITEM_MULTI {smeting_item_list[uid, materials]}: one smelting attempt per listed item
/// (see <see cref="SmeltingService"/>) -> GAME_CLIENT_SMELTING_ITEM_MULTI with a result per item. Totals are kept for
/// CLIENT_GAME_SMELTING_ITEM_MULTI_TOTAL_REWARD.
/// </summary>
[Packet(PacketType.ClientGameSmeltingItemMulti)]
public sealed class SmeltingItemMultiHandler(SmeltingService smelting, GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_SMELTING_ITEM_MULTI>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SMELTING_ITEM_MULTI req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_SMELTING_ITEM_MULTI();
        var changes = new ItemChanges();

        // The session counts successes in Level and broken items in Exp.
        var session = await growth.GetAsync(characterId, GrowthKind.SmeltingMulti, 0);
        if (req.IsStart)
        {
            session.Level = 0;
            session.Exp = 0;
        }

        foreach (var entry in req.SmetingItemList)
        {
            var materials = entry.MaterialItemList
                .Select(material => (material.Itemuid, Math.Max(1, material.Itemcount)))
                .ToList();
            var smelt = await smelting.SmeltAsync(characterId, entry.SmeltingItemuid, materials, changes);
            if (smelt.Result != ItemOpsService.Ok)
            {
                // Report the first failure only while nothing has been smelted yet.
                if (reply.SmeltingResult.Count == 0)
                {
                    reply.Result = (uint)smelt.Result;
                }

                continue;
            }

            RecordSmelt(reply, session, entry.SmeltingItemuid, smelt);
        }

        if (reply.SmeltingResult.Count > 0)
        {
            reply.Result = 0;
        }

        await smelting.SaveAsync();

        reply.Costinfo.AddRange(changes.Costs);
        reply.MaterialItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientSmeltingItemMulti, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }

    private static void RecordSmelt(
        GAME_CLIENT_SMELTING_ITEM_MULTI reply,
        CharacterGrowth session,
        ulong smeltedUid,
        SmeltResult smelt)
    {
        reply.SmeltingResult.Add((uint)smelt.Outcome);
        if (smelt.Broken)
        {
            reply.BreakItemUid.Add(smeltedUid);
            session.Exp++;
        }
        else if (smelt.Item is not null)
        {
            reply.SmeltingIteminfo.Add(ItemOpsService.View(smelt.Item));
        }

        if (smelt.Outcome == SmeltOutcome.Success)
        {
            session.Level++;
        }
    }
}
