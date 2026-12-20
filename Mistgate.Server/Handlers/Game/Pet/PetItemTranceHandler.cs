using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Transcendence;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>
/// CLIENT_GAME_PET_ITEM_TRANCE {pet_tid, slot_id, trance_item_uid, material_itemuid, use_item_add_rate}: special
/// enhancement of a spirit treasure (see <see cref="TranscendenceService"/>) -> GAME_CLIENT_PET_ITEM_TRANCE {result,
/// trance_result, the treasure, the currencies paid, the used stacks, and on a great failure the destroyed treasure's
/// uid and the pieces it left}. Every paid attempt counts on the spirit treasure special enhancement counters, and the
/// stats are sent again.
/// </summary>
[Packet(PacketType.ClientGamePetItemTrance)]
public sealed class PetItemTranceHandler(
    TranscendenceService transcendence,
    ItemOpsService itemOps,
    PlayDataService playData,
    CharacterStatsService stats) : PacketHandler<CLIENT_GAME_PET_ITEM_TRANCE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PET_ITEM_TRANCE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var request = new TranscendenceRequest(
            TranscendenceTarget.SpiritTreasure,
            req.TranceItemUid,
            req.MaterialItemuid,
            req.UseItemAddRate,
            req.PetTid,
            req.SlotId);

        var outcome = await transcendence.TranscendAsync(characterId, request, changes);
        if (outcome.Result == 0)
        {
            var succeeded = outcome.Roll == TranscendenceResult.Success;
            await playData.TrackAsync(ctx, characterId, PlayDataEvents.SpiritTreasureTranscended(succeeded));
            await transcendence.SaveAsync();
        }

        var reply = new GAME_CLIENT_PET_ITEM_TRANCE
        {
            Result = (uint)outcome.Result,
            TranceResult = (uint)outcome.Roll,
            BreakItemUid = (ulong)outcome.DestroyedUid,
            PetTid = req.PetTid,
            SlotId = req.SlotId,
        };
        if (outcome.Item is not null)
        {
            reply.TranceIteminfo = ItemOpsService.View(outcome.Item);
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.MaterialItems.AddRange(changes.Stacks);
        reply.BreakPiecesItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientPetItemTrance, reply);
        await stats.PushAsync(ctx, characterId);
    }
}
