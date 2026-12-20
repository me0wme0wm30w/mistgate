using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_ITEM_COMPOSE {material_list[compose groups]}: one composition per group -> GAME_CLIENT_ITEM_COMPOSE.
/// </summary>
[Packet(PacketType.ClientGameItemCompose)]
public sealed class ItemComposeHandler(ComposeService compose, ItemOpsService itemOps) : PacketHandler<CLIENT_GAME_ITEM_COMPOSE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_COMPOSE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var character = await itemOps.CharacterAsync(characterId);
        var classId = character?.ClassId ?? 1;
        var changes = new ItemChanges();
        var reply = new GAME_CLIENT_ITEM_COMPOSE { Result = ItemOpsService.ErrMaterial };

        foreach (var group in req.MaterialList)
        {
            var (result, data) = await compose.ComposeAsync(characterId, classId, group.CompseMaterialList, changes);
            if (result != ItemOpsService.Ok)
            {
                // Report the first failure only while nothing has been composed yet.
                if (reply.CompseResultData.Count == 0)
                {
                    reply.Result = result;
                }

                continue;
            }

            reply.Result = ItemOpsService.Ok;
            reply.CompseResultData.Add(data);
        }

        if (reply.Result == ItemOpsService.Ok)
        {
            await compose.SaveAsync();
        }

        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));
        reply.UpdateCostInfos.AddRange(changes.Costs);

        await ctx.SendAsync(PacketType.GameClientItemCompose, reply);
    }
}
