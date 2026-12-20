using Mistgate.Game.DeadValley;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DeadValley;

/// <summary>
/// CLIENT_GAME_DEADVALLEY_CANCEL_REQ (60704): withdraw a Dead Valley entry request (officially: leave the manager's
/// matching queue). The current client never sends it and it has no message of its own; it pairs with the (empty)
/// CLIENT_GAME_DEADVALLEY_ENTER_REQ and is answered on GAME_CLIENT_DEADVALLEY_ENTER_ACK. Entry is immediate here
/// (DeadvalleyEnterReqHandler warps right away), so there is never a pending request to withdraw:
/// DEADVALLEY_ERROR_CANCEL_FAIL (DEADVALLEY_ERROR_NOT_AVAILABLE without DEAD_VALLEY_INFO), followed by
/// GAME_CLIENT_DEADVALLEY_STATE with the real state (1 = in the Dead Valley stage) so the client UI resyncs.
/// </summary>
[Packet(PacketType.ClientGameDeadvalleyCancelReq)]
public sealed class DeadvalleyCancelReqHandler(DeadValleyService valley, WorldService world)
    : PacketHandler<CLIENT_GAME_DEADVALLEY_ENTER_REQ>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DEADVALLEY_ENTER_REQ req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var info = valley.Info;
        var error = info is null ? PacketError.DeadvalleyErrorNotAvailable : PacketError.DeadvalleyErrorCancelFail;

        await ctx.SendAsync(
            PacketType.GameClientDeadvalleyEnterAck,
            new GAME_CLIENT_DEADVALLEY_ENTER_ACK { Result = (int)error });
        var inValley = info is not null
                       && world.Find(characterId) is { } player
                       && player.StageId == info.Int("StageId");

        await ctx.SendAsync(
            PacketType.GameClientDeadvalleyState,
            new GAME_CLIENT_DEADVALLEY_STATE { State = inValley ? 1 : 0 });
    }
}
