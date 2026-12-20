using Mistgate.Domain.Dominions;
using Mistgate.Game;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_SABUK_IMPERIAL_ORDER_CHANGE -> WORLD_CLIENT_DOMINION_SABUK_IMPERIAL_ORDER_CHANGE. Sabuk
/// master's per-world imperial order.
/// </summary>
[Packet(PacketType.ClientWorldDominionSabukImperialOrderChange)]
public sealed class DominionSabukImperialOrderChangeHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_SABUK_IMPERIAL_ORDER_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_SABUK_IMPERIAL_ORDER_CHANGE req)
    {
        var response = new WORLD_CLIENT_DOMINION_SABUK_IMPERIAL_ORDER_CHANGE
        {
            TargetWorldId = req.TargetWorldId,
            IsGive = req.IsGive,
            DominionBuffId = req.DominionBuffId,
        };

        var buff = dominions.Guilds.Data.Table("GUILD_DOMINION_BUFF").Find("DominionBuffId", req.DominionBuffId);
        var (dominion, guild, _, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            GuildWarRules.SabukDominionId,
            PacketError.DominionImperialOrderFailNotMatchGuild,
            PacketError.DominionImperialOrderFailNotAuthority);

        if (error == PacketError.None && req.IsGive && buff is null)
        {
            error = PacketError.DominionImperialOrderFail;
        }

        if (error == PacketError.None)
        {
            error = await ChangeOrderAsync(req, dominion, guild, buff, response);
        }

        if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
        }

        await ctx.SendAsync(PacketType.WorldClientDominionSabukImperialOrderChange, response);
    }

    private async Task<PacketError> ChangeOrderAsync(
        CLIENT_WORLD_DOMINION_SABUK_IMPERIAL_ORDER_CHANGE req,
        Domain.Dominions.Dominion dominion,
        Domain.Guilds.Guild guild,
        CsvRow? buff,
        WORLD_CLIENT_DOMINION_SABUK_IMPERIAL_ORDER_CHANGE response)
    {
        var orders = await dominions.AppointmentsAsync(dominion.Id, DominionAppointmentKind.SabukImperialOrder);
        var current = orders.FirstOrDefault(order => order.WorldId == (int)req.TargetWorldId);

        if (req.IsGive)
        {
            if (current is { EndAt: { } endAt } && endAt > DateTime.UtcNow)
            {
                return PacketError.DominionImperialOrderFailAlreadyExist;
            }

            var cost = -buff!.Long("DominionBuffCostValue");
            if (await dominions.AddCurrencyAsync(dominion.Id, buff.Int("DominionBuffCostType"), cost) is null)
            {
                return PacketError.DominionImperialOrderFailNotEnoughTax;
            }

            if (current is not null)
            {
                dominions.Remove(current);
            }

            current = dominions.Appoint(
                dominion.Id,
                DominionAppointmentKind.SabukImperialOrder,
                (int)req.DominionBuffId,
                guild.Id,
                guild.Name,
                (int)req.TargetWorldId,
                endAt: DateTime.UtcNow.AddDays(1));
        }
        else if (current is not null)
        {
            dominions.Remove(current);
            current = null;
        }

        await dominions.Guilds.SaveAsync();

        var remainingOrders = await dominions.AppointmentsAsync(
            dominion.Id,
            DominionAppointmentKind.SabukImperialOrder);
        response.ImperialOrderCount = remainingOrders.Count;
        response.DominionSabukImperialorderInfo = new _dominion_sabuk_imperialorder_info
        {
            WorldId = req.TargetWorldId,
            ImperialOrderBuff = (uint)(current?.Tid ?? 0),
            ImperialOrderEndBuffTime = current?.EndAt is { } endTime ? (ulong)UnixTime.Seconds(endTime) : 0,
            GuildInfo = GuildService.Simple(guild),
        };

        return PacketError.None;
    }
}
