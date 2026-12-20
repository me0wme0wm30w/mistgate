using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Transcendence;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MAGICSTONE_TRANCE_ITEM {trance_itemuid, material_itemuid, use_item_add_rate}: special enhancement of a
/// magic stone (see <see cref="TranscendenceService"/>) -> GAME_CLIENT_MAGICSTONE_TRANCE_ITEM {result, trance_result,
/// the magic stone, the currencies paid, the used stacks, and on a great failure the destroyed stone's uid and the
/// pieces it left}. Every paid attempt counts on the magic stone transcend counters, and the stats are sent again.
/// </summary>
[Packet(PacketType.ClientGameMagicstoneTranceItem)]
public sealed class MagicstoneTranceItemHandler(
    TranscendenceService transcendence,
    ItemOpsService itemOps,
    PlayDataService playData,
    CharacterStatsService stats) : PacketHandler<CLIENT_GAME_MAGICSTONE_TRANCE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAGICSTONE_TRANCE_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var request = new TranscendenceRequest(
            TranscendenceTarget.MagicStone,
            req.TranceItemuid,
            req.MaterialItemuid,
            req.UseItemAddRate);

        var outcome = await transcendence.TranscendAsync(characterId, request, changes);
        if (outcome.Result == 0)
        {
            var succeeded = outcome.Roll == TranscendenceResult.Success;
            await playData.TrackAsync(ctx, characterId, PlayDataEvents.MagicStoneTranscended(succeeded));
            await transcendence.SaveAsync();
        }

        var reply = new GAME_CLIENT_MAGICSTONE_TRANCE_ITEM
        {
            Result = (uint)outcome.Result,
            TranceResult = (uint)outcome.Roll,
            BreakItemUid = (ulong)outcome.DestroyedUid,
        };
        if (outcome.Item is not null)
        {
            reply.TranceIteminfo = ItemOpsService.View(outcome.Item);
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.MaterialItems.AddRange(changes.Stacks);
        reply.BreakPiecesItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientMagicstoneTranceItem, reply);
        await stats.PushAsync(ctx, characterId);
    }
}
