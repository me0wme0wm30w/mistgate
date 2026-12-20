using Mistgate.Game.DeadValley;
using Mistgate.Game.Instances;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DeadValley;

/// <summary>
/// CLIENT_GAME_DEADVALLEY_ENTER_REQ (no own reply) -> records the stay, pushes GAME_CLIENT_DEADVALLEY_ENTER_ACK and
/// warps into DEAD_VALLEY_INFO.StageId.
/// </summary>
[Packet(PacketType.ClientGameDeadvalleyEnterReq)]
public sealed class DeadvalleyEnterReqHandler(DeadValleyService valley, DungeonService dungeons, WarpService warps)
    : PacketHandler<CLIENT_GAME_DEADVALLEY_ENTER_REQ>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DEADVALLEY_ENTER_REQ req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var info = valley.Info;
        if (info is null)
        {
            await ctx.SendAsync(
                PacketType.GameClientDeadvalleyEnterAck,
                new GAME_CLIENT_DEADVALLEY_ENTER_ACK { Result = (int)PacketError.CommonCanNotUseContents });
            return;
        }

        var (result, bag, stay) = await dungeons.EnterAsync(
            characterId,
            DungeonService.DeadValley,
            info.Int("InfoId"),
            info.Int("StageId"),
            0,
            0,
            0,
            0,
            0,
            0,
            info.Int("BattleTime"));

        await ctx.SendAsync(
            PacketType.GameClientDeadvalleyEnterAck,
            new GAME_CLIENT_DEADVALLEY_ENTER_ACK { Result = result });
        if (result != 0)
        {
            return;
        }

        var target = warps.StartOf(info.Int("StageId"));
        if (target is not null)
        {
            await warps.WarpAsync(ctx, target);
        }

        await ctx.SendAsync(PacketType.GameClientDeadvalleyState, new GAME_CLIENT_DEADVALLEY_STATE { State = 1 });
    }
}
