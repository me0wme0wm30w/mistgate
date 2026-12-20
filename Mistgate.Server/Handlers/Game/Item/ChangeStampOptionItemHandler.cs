using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_CHANGE_STAMP_OPTION_ITEM {item_uid, is_special}: roll a candidate stamp option
/// (ITEM_ATTRIBUTE.StampOptionGroupId) -> GAME_CLIENT_CHANGE_STAMP_OPTION_ITEM.
/// </summary>
[Packet(PacketType.ClientGameChangeStampOptionItem)]
public sealed class ChangeStampOptionItemHandler(RerollService rerolls, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_CHANGE_STAMP_OPTION_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_STAMP_OPTION_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_CHANGE_STAMP_OPTION_ITEM { IsSpecial = req.IsSpecial };
        var item = await itemOps.FindAsync(characterId, req.ItemUid);

        if (item is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else
        {
            var options = rerolls.RollStamp(item);
            var payload = ItemOpsService.EncodeOptions(options);
            await rerolls.SetPendingAsync(characterId, RerollKind.StampOption, item.Id, payload, req.IsSpecial);
            await rerolls.SaveAsync();

            reply.ChangeResult = 1;
            reply.RandomOptionList.AddRange(ItemOpsService.OptionInfos(options));
        }

        await ctx.SendAsync(PacketType.GameClientChangeStampOptionItem, reply);
    }
}
