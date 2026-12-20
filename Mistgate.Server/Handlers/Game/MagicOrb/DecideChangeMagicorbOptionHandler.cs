using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_DECIDE_CHANGE_MAGICORB_OPTION {item_uid, is_new_option}: keep or drop the pending orb options ->
/// GAME_CLIENT_DECIDE_CHANGE_MAGICORB_OPTION.
/// </summary>
[Packet(PacketType.ClientGameDecideChangeMagicorbOption)]
public sealed class DecideChangeMagicorbOptionHandler(
    RerollService rerolls,
    ItemOpsService itemOps,
    CharacterStatsService stats) : PacketHandler<CLIENT_GAME_DECIDE_CHANGE_MAGICORB_OPTION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DECIDE_CHANGE_MAGICORB_OPTION req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_DECIDE_CHANGE_MAGICORB_OPTION();
        var item = await itemOps.FindAsync(characterId, req.ItemUid);
        var pending = await rerolls.PendingAsync(characterId, RerollKind.MagicOrbOption);

        if (item is null || pending is null || pending.ItemUid != item.Id)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            if (req.IsNewOption)
            {
                RerollService.ApplyRandom(item, ItemOpsService.DecodeOptions(pending.Payload));
            }

            rerolls.Clear(pending);
            await rerolls.SaveAsync();
        }

        if (item is not null)
        {
            reply.TargetItem = await itemOps.ViewFullAsync(item);
        }

        await ctx.SendAsync(PacketType.GameClientDecideChangeMagicorbOption, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
