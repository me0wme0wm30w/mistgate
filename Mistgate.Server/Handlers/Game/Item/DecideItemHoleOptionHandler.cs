using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_DECIDE_ITEM_HOLE_OPTION {item_uid, is_new_hole_option}: keep or drop the pending hole option
/// -> GAME_CLIENT_DECIDE_ITEM_HOLE_OPTION.
/// </summary>
[Packet(PacketType.ClientGameDecideItemHoleOption)]
public sealed class DecideItemHoleOptionHandler(
    RerollService rerolls,
    ItemOpsService itemOps,
    CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_DECIDE_ITEM_HOLE_OPTION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DECIDE_ITEM_HOLE_OPTION req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_DECIDE_ITEM_HOLE_OPTION();
        var item = await itemOps.FindAsync(characterId, req.ItemUid);
        var pending = await rerolls.PendingAsync(characterId, RerollKind.Hole);

        if (item is null || pending is null || pending.ItemUid != item.Id)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            if (req.IsNewHoleOption)
            {
                var hole = RerollService.DecodeHole(pending.Payload);
                await rerolls.SetExtraAsync(item.Id, ItemExtraKind.Hole, new ItemExtraOption
                {
                    Slot = (int)hole.HoleSlot,
                    Value1 = (int)hole.MainHoleOptionIndex,
                    SubValues = string.Join(',', hole.SubHoleOptionIndex),
                });
                item.HoleCount = Math.Max(item.HoleCount, (int)hole.HoleSlot);
            }

            rerolls.Clear(pending);
            await rerolls.SaveAsync();
        }

        if (item is not null)
        {
            reply.TargetItem = await itemOps.ViewFullAsync(item);
        }

        await ctx.SendAsync(PacketType.GameClientDecideItemHoleOption, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
