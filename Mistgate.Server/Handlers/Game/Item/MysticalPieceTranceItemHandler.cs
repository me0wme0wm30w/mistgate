using Mistgate.Game.Items;
using Mistgate.Game.Items.Transcendence;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MYSTICAL_PIECE_TRANCE_ITEM {trance_itemuid, material_itemuid, use_item_add_rate}: special enhancement of
/// a mystical piece (see <see cref="TranscendenceService"/>) -> GAME_CLIENT_MYSTICAL_PIECE_TRANCE_ITEM {result,
/// trance_result, the piece, the currencies paid, the used stacks, and on a great failure the destroyed piece's uid and
/// the pieces it left}. The stats are sent again. No play-data counter counts these attempts.
/// </summary>
[Packet(PacketType.ClientGameMysticalPieceTranceItem)]
public sealed class MysticalPieceTranceItemHandler(
    TranscendenceService transcendence,
    ItemOpsService itemOps,
    CharacterStatsService stats) : PacketHandler<CLIENT_GAME_MYSTICAL_PIECE_TRANCE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MYSTICAL_PIECE_TRANCE_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var request = new TranscendenceRequest(
            TranscendenceTarget.MysticalPiece,
            req.TranceItemuid,
            req.MaterialItemuid,
            req.UseItemAddRate);

        var outcome = await transcendence.TranscendAsync(characterId, request, changes);
        if (outcome.Result == 0)
        {
            await transcendence.SaveAsync();
        }

        var reply = new GAME_CLIENT_MYSTICAL_PIECE_TRANCE_ITEM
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

        await ctx.SendAsync(PacketType.GameClientMysticalPieceTranceItem, reply);
        await stats.PushAsync(ctx, characterId);
    }
}
