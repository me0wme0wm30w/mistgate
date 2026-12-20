using Mistgate.Domain.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_GET_CHANGE_HOLE_OPTION -> GAME_CLIENT_GET_CHANGE_HOLE_OPTION {pending hole option candidate}.
/// </summary>
[Packet(PacketType.ClientGameGetChangeHoleOption)]
public sealed class GetChangeHoleOptionHandler(RerollService rerolls) : PacketHandler<CLIENT_GAME_GET_CHANGE_HOLE_OPTION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_CHANGE_HOLE_OPTION req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_GET_CHANGE_HOLE_OPTION();

        if (await rerolls.PendingAsync(characterId, RerollKind.Hole) is { } pending)
        {
            reply.ItemUid = (ulong)pending.ItemUid;
            reply.HoleOptionInfo = RerollService.DecodeHole(pending.Payload);
        }

        await ctx.SendAsync(PacketType.GameClientGetChangeHoleOption, reply);
    }
}
