using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Sublimation;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MAKE_LOFTY {lofty_id, material_item_list}: one Altar of Sublimation attempt (see
/// <see cref="SublimationService"/>) -> GAME_CLIENT_MAKE_LOFTY {result, lofty_result, lofty_item_uid (the reward, or
/// the returned center material), the used stacks, the new item and the currencies paid}. Every paid attempt counts on
/// the altar's play-data counter of its recipe.
/// </summary>
[Packet(PacketType.ClientGameMakeLofty)]
public sealed class MakeLoftyHandler(SublimationService sublimation, ItemOpsService itemOps, PlayDataService playData)
    : PacketHandler<CLIENT_GAME_MAKE_LOFTY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAKE_LOFTY req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var materialUids = req.MaterialItemList.Select(material => material.ItemUid).ToList();

        var outcome = await sublimation.SublimateAsync(characterId, req.LoftyId, materialUids, changes);
        if (outcome.Result == 0)
        {
            await playData.TrackAsync(ctx, characterId, PlayDataEvents.Sublimated(req.LoftyId));
            await sublimation.SaveAsync();
        }

        var reply = new GAME_CLIENT_MAKE_LOFTY
        {
            Result = outcome.Result,
            LoftyResult = (int)outcome.Roll,
            LoftyItemUid = (ulong)(outcome.Item?.Id ?? 0),
        };
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));
        reply.UpdateCostInfos.AddRange(changes.Costs);

        await ctx.SendAsync(PacketType.GameClientMakeLofty, reply);
    }
}
