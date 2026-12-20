using Mistgate.Domain.Dominions;
using Mistgate.Game;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_GET_DOMINION_SABUK_IMPERIAL_ORDER_INFO -> WORLD_CLIENT_GET_DOMINION_SABUK_IMPERIAL_ORDER_INFO. Active
/// sabuk imperial orders per world.
/// </summary>
[Packet(PacketType.ClientWorldGetDominionSabukImperialOrderInfo)]
public sealed class GetDominionSabukImperialOrderInfoHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_GET_DOMINION_SABUK_IMPERIAL_ORDER_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GET_DOMINION_SABUK_IMPERIAL_ORDER_INFO req)
    {
        var orders = await dominions.AppointmentsAsync(
            GuildWarRules.SabukDominionId,
            DominionAppointmentKind.SabukImperialOrder);

        var response = new WORLD_CLIENT_GET_DOMINION_SABUK_IMPERIAL_ORDER_INFO();
        foreach (var order in orders)
        {
            if (order.EndAt is { } endAt && endAt < DateTime.UtcNow) continue;

            var issuer = await dominions.Guilds.FindAsync(order.TargetId);
            response.DominionSabukImperialorderInfoList.Add(new _dominion_sabuk_imperialorder_info
            {
                WorldId = (uint)order.WorldId,
                ImperialOrderBuff = (uint)order.Tid,
                ImperialOrderEndBuffTime = order.EndAt is { } endTime ? (ulong)UnixTime.Seconds(endTime) : 0,
                GuildInfo = GuildService.Simple(issuer),
            });
        }

        await ctx.SendAsync(PacketType.WorldClientGetDominionSabukImperialOrderInfo, response);
    }
}
