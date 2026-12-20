using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_DECIDE_CHANGE_STAMP_OPTION {item_uid, is_new_option}: keep or drop the pending stamp option
/// -> GAME_CLIENT_DECIDE_CHANGE_STAMP_OPTION.
/// </summary>
[Packet(PacketType.ClientGameDecideChangeStampOption)]
public sealed class DecideChangeStampOptionHandler(RerollService rerolls, ItemOpsService itemOps, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_DECIDE_CHANGE_STAMP_OPTION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DECIDE_CHANGE_STAMP_OPTION req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_DECIDE_CHANGE_STAMP_OPTION();
        var item = await itemOps.FindAsync(characterId, req.ItemUid);
        var pending = await rerolls.PendingAsync(characterId, RerollKind.StampOption);

        if (item is null || pending is null || pending.ItemUid != item.Id)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            if (req.IsNewOption)
            {
                var stamps = ItemOpsService.DecodeOptions(pending.Payload).Select((option, index) => new ItemExtraOption
                {
                    Slot = index + 1,
                    Value1 = option.Type,
                    Value2 = option.Value,
                });
                await rerolls.ReplaceExtrasAsync(item.Id, ItemExtraKind.Stamp, stamps);
            }

            rerolls.Clear(pending);
            await rerolls.SaveAsync();
        }

        if (item is not null)
        {
            reply.TargetItem = await itemOps.ViewFullAsync(item);
        }

        await ctx.SendAsync(PacketType.GameClientDecideChangeStampOption, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
