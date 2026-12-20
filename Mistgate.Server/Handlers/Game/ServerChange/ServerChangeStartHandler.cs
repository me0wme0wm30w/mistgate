using Mistgate.Game.Items;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_SERVER_CHANGE_START (Wayfarer Travel) -> GAME_CLIENT_SERVER_CHANGE_START: conditions
/// (SERVER_CHANGE_CONDITION type 1), cost (Wayfarer Travel Pass), then the character moves to the target world. On
/// success
/// the client drops the connection and reconnects; the character is then listed on the target world.
/// </summary>
[Packet(PacketType.ClientGameServerChangeStart)]
public sealed class ServerChangeStartHandler(ServerChangeService changes)
    : PacketHandler<CLIENT_GAME_SERVER_CHANGE_START>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SERVER_CHANGE_START req)
    {
        var (transferResult, itemChanges) = await changes.TransferAsync(ctx, req.TargetWorldId);
        if (transferResult == 0)
        {
            await ItemOpsService.PushAsync(ctx, itemChanges);
        }

        var reply = new GAME_CLIENT_SERVER_CHANGE_START { TargetWorldId = req.TargetWorldId, Result = transferResult };
        reply.UseCostList.AddRange(itemChanges.Costs);

        await ctx.SendAsync(PacketType.GameClientServerChangeStart, reply);
    }
}
