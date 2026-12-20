using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_DECIDE_CHANGE_ITEM_PASSIVE {item_uid, is_new_passive}: keep or drop the pending passives
/// -> GAME_CLIENT_DECIDE_CHANGE_ITEM_PASSIVE.
/// </summary>
[Packet(PacketType.ClientGameDecideChangeItemPassive)]
public sealed class DecideChangeItemPassiveHandler(RerollService rerolls, ItemOpsService itemOps, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_DECIDE_CHANGE_ITEM_PASSIVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DECIDE_CHANGE_ITEM_PASSIVE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_DECIDE_CHANGE_ITEM_PASSIVE();
        var item = await itemOps.FindAsync(characterId, req.ItemUid);
        var pending = await rerolls.PendingAsync(characterId, RerollKind.Passive);

        if (item is null || pending is null || pending.ItemUid != item.Id)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            if (req.IsNewPassive)
            {
                var passives = RerollService.DecodePassives(pending.Payload).Select(passive => new ItemExtraOption
                {
                    Slot = (int)passive.Slot,
                    Value1 = (int)passive.Id,
                    Value2 = (int)passive.Level,
                });
                await rerolls.ReplaceExtrasAsync(item.Id, ItemExtraKind.Passive, passives);
            }

            rerolls.Clear(pending);
            await rerolls.SaveAsync();
        }

        if (item is not null)
        {
            reply.TargetItem = await itemOps.ViewFullAsync(item);
        }

        await ctx.SendAsync(PacketType.GameClientDecideChangeItemPassive, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
