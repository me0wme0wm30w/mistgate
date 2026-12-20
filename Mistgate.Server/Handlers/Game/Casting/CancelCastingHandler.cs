using Mistgate.Game.Casting;
using Mistgate.Game.Objects;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Casting;

/// <summary>
/// CLIENT_GAME_CANCEL_CASTING -> GAME_CLIENT_CANCEL_CASTING to the caster and observers; the pending success is
/// dropped.
/// </summary>
[Packet(PacketType.ClientGameCancelCasting)]
public sealed class CancelCastingHandler(CastingRegistry casts, WorldService world, GatherService gather)
    : PacketHandler<CLIENT_GAME_CANCEL_CASTING>
{
    public const int CancelByUser = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CANCEL_CASTING req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var cast = casts.End(characterId);
        var cancel = new _packet_s_cancel_casting
        {
            CastingUserUid = (ulong)characterId,
            CastingType = cast?.Type ?? 0,
            CancelReason = CancelByUser,
        };

        await ctx.SendAsync(PacketType.GameClientCancelCasting, cancel);

        if (world.Find(characterId) is { } player)
        {
            // Frees the object's use slot.
            gather.Cancelled(player, cast);
            await world.BroadcastAsync(player, PacketType.GameClientCancelCasting, cancel);
        }
    }
}
