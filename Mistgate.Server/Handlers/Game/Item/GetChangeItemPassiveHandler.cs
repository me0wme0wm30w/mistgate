using Mistgate.Domain.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_GET_CHANGE_ITEM_PASSIVE -> GAME_CLIENT_GET_CHANGE_ITEM_PASSIVE {pending passive candidate}.
/// </summary>
[Packet(PacketType.ClientGameGetChangeItemPassive)]
public sealed class GetChangeItemPassiveHandler(RerollService rerolls) : PacketHandler<CLIENT_GAME_GET_CHANGE_ITEM_PASSIVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_CHANGE_ITEM_PASSIVE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_GET_CHANGE_ITEM_PASSIVE();

        if (await rerolls.PendingAsync(characterId, RerollKind.Passive) is { } pending)
        {
            var hold = new _hold_passive_info { ItemUid = (ulong)pending.ItemUid };
            hold.HoldPassiveList.AddRange(RerollService.DecodePassives(pending.Payload));
            reply.HoldPassiveList.Add(hold);
        }

        await ctx.SendAsync(PacketType.GameClientGetChangeItemPassive, reply);
    }
}
