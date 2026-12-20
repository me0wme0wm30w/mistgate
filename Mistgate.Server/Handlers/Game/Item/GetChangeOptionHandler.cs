using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_GET_CHANGE_OPTION {option_contents_type}: the pending option candidate (random, or stamp for contents
/// type 2) -> GAME_CLIENT_GET_CHANGE_OPTION.
/// </summary>
[Packet(PacketType.ClientGameGetChangeOption)]
public sealed class GetChangeOptionHandler(RerollService rerolls) : PacketHandler<CLIENT_GAME_GET_CHANGE_OPTION>
{
    private const int StampContentsType = 2;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_CHANGE_OPTION req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var kind = req.OptionContentsType == StampContentsType ? RerollKind.StampOption : RerollKind.RandomOption;
        var pending = await rerolls.PendingAsync(characterId, kind);

        var reply = new GAME_CLIENT_GET_CHANGE_OPTION { OptionContentsType = req.OptionContentsType };
        if (pending is not null)
        {
            var options = ItemOpsService.DecodeOptions(pending.Payload);
            reply.ItemUid = (ulong)pending.ItemUid;
            reply.IsSpecial = pending.IsSpecial;
            reply.RandomOptionList.AddRange(ItemOpsService.OptionInfos(options));

            if (kind == RerollKind.RandomOption)
            {
                reply.LockOptionSlotList.AddRange(RandomOptionPayload.LockedSlots(pending.Payload));
            }
        }

        await ctx.SendAsync(PacketType.GameClientGetChangeOption, reply);
    }
}
