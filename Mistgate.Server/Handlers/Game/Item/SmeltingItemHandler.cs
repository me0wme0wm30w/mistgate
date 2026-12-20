using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_SMELTING_ITEM {smelting_itemuid, material_item_list}: enhance an item one step using ITEM_SMELTING
/// (Grade, MainType, SubType, SmetingCount): costs, success / keep / down / break rates -> GAME_CLIENT_SMELTING_ITEM.
/// </summary>
[Packet(PacketType.ClientGameSmeltingItem)]
public sealed class SmeltingItemHandler(SmeltingService smelting, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_SMELTING_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SMELTING_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_SMELTING_ITEM();
        var changes = new ItemChanges();

        var materials = req.MaterialItemList
            .Select(material => (material.Itemuid, Math.Max(1, material.Itemcount)))
            .ToList();
        if (req.IsAddProbability && req.AddProbabilityUid != 0)
        {
            materials.Add((req.AddProbabilityUid, 1));
        }

        var smelt = await smelting.SmeltAsync(characterId, req.SmeltingItemuid, materials, changes);
        if (smelt.Result == ItemOpsService.Ok)
        {
            await smelting.SaveAsync();
        }

        reply.Result = (uint)smelt.Result;
        reply.SmeltingResult = (uint)smelt.Outcome;
        if (smelt.Result == ItemOpsService.Ok)
        {
            reply.Costinfo.AddRange(changes.Costs);
            reply.MaterialItems.AddRange(changes.Stacks);

            if (smelt.Broken)
            {
                reply.BreakItemUid = req.SmeltingItemuid;
            }
            else if (smelt.Item is not null)
            {
                reply.SmeltingIteminfo = ItemOpsService.View(smelt.Item);
            }
        }

        await ctx.SendAsync(PacketType.GameClientSmeltingItem, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
