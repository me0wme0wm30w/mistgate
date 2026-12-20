using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_GET_CHANGE_MAGICORB_OPTION -> GAME_CLIENT_GET_CHANGE_MAGICORB_OPTION {pending orb option candidate}.
/// </summary>
[Packet(PacketType.ClientGameGetChangeMagicorbOption)]
public sealed class GetChangeMagicorbOptionHandler(RerollService rerolls)
    : PacketHandler<CLIENT_GAME_GET_CHANGE_MAGICORB_OPTION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_CHANGE_MAGICORB_OPTION req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_GET_CHANGE_MAGICORB_OPTION();

        if (await rerolls.PendingAsync(characterId, RerollKind.MagicOrbOption) is { } pending)
        {
            var options = ItemOpsService.DecodeOptions(pending.Payload);

            reply.ItemUid = (ulong)pending.ItemUid;
            reply.RandomOptionList.AddRange(ItemOpsService.OptionInfos(options));
        }

        await ctx.SendAsync(PacketType.GameClientGetChangeMagicorbOption, reply);
    }
}
