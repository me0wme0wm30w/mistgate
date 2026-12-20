using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Transcendence;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_TRANSCENDENCE_ITEM {transcendence_item_uid, material_itemuid}: the general special enhancement request.
/// It runs the same rated attempt as the per-kind requests (see <see cref="TranscendenceService"/>), the kind taken
/// from the item; it carries no booster flag, so no booster is used, and material_itemuid can only name the stone
/// stack. -> GAME_CLIENT_TRANSCENDENCE_ITEM {del_itemuid (the item, when a great failure destroyed it), costInfo,
/// update_item}; the used stacks and currencies are pushed, the attempt counts like its kind's own request and the
/// stats are sent again.
/// </summary>
[Packet(PacketType.ClientGameTranscendenceItem)]
public sealed class TranscendenceItemHandler(
    TranscendenceService transcendence,
    PlayDataService playData,
    CharacterStatsService stats) : PacketHandler<_packet_c_transcendence_item>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_transcendence_item req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var reply = new _packet_s_transcendence_item();

        var target = await transcendence.TargetOfAsync(characterId, req.TranscendenceItemUid);
        if (target is { } kind)
        {
            var request = new TranscendenceRequest(kind, req.TranscendenceItemUid, req.MaterialItemuid, UseBooster: false);
            var outcome = await transcendence.TranscendAsync(characterId, request, changes);

            if (outcome.Result == 0)
            {
                await playData.TrackAsync(ctx, characterId, TranscendenceCounters.Events(kind, outcome.Roll));
                await transcendence.SaveAsync();
            }

            reply.DelItemuid = (ulong)outcome.DestroyedUid;
            if (outcome.Item is not null)
            {
                reply.UpdateItem = ItemOpsService.View(outcome.Item);
            }

            reply.CostInfo = changes.Costs.FirstOrDefault();
        }

        await ctx.SendAsync(PacketType.GameClientTranscendenceItem, reply);
        await ItemOpsService.PushAsync(ctx, changes);
        await stats.PushAsync(ctx, characterId);
    }
}
