using Mistgate.Game.Items;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_SERVER_EXPEDITION_START -> GAME_CLIENT_SERVER_EXPEDITION_START {result, target, ip, port}: conditions
/// (SERVER_CHANGE_CONDITION type 2), Expedition Participation Ticket, then the client reconnects to the target world's
/// Gateway and continues with TRANS_SERVER_SELECT_CHARACTER.
/// </summary>
[Packet(PacketType.ClientGameServerExpeditionStart)]
public sealed class ServerExpeditionStartHandler(ExpeditionService expeditions)
    : PacketHandler<CLIENT_GAME_SERVER_EXPEDITION_START>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SERVER_EXPEDITION_START req)
    {
        var (reply, itemChanges) = await expeditions.StartExpeditionAsync(ctx, req.TargetWorldId, req.AssassinMode);
        if (reply.Result == 0)
        {
            await ItemOpsService.PushAsync(ctx, itemChanges);
        }

        await ctx.SendAsync(PacketType.GameClientServerExpeditionStart, reply);
    }
}
