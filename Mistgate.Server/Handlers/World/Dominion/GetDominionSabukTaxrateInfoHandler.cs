using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_GET_DOMINION_SABUK_TAXRATE_INFO -> WORLD_CLIENT_GET_DOMINION_SABUK_TAXRATE_INFO. Sabuk tax rates per
/// world and money type.
/// </summary>
[Packet(PacketType.ClientWorldGetDominionSabukTaxrateInfo)]
public sealed class GetDominionSabukTaxrateInfoHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_GET_DOMINION_SABUK_TAXRATE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GET_DOMINION_SABUK_TAXRATE_INFO req)
    {
        var rates = await dominions.AppointmentsAsync(
            GuildWarRules.SabukDominionId,
            DominionAppointmentKind.SabukTaxRate);

        var response = new WORLD_CLIENT_GET_DOMINION_SABUK_TAXRATE_INFO();
        foreach (var worldRates in rates.GroupBy(rate => rate.WorldId))
        {
            var guild = await dominions.Guilds.FindAsync(worldRates.First().TargetId);

            var info = new _dominion_sabuk_taxrate_info
            {
                WorldId = (uint)worldRates.Key,
                GuildInfo = GuildService.Simple(guild),
            };
            info.SabukTaxrateInfos.AddRange(worldRates.Select(rate => new _sabuk_taxrate_info
            {
                MoneyType = rate.Tid,
                TaxRate = rate.Value,
            }));

            response.DominionSabukTaxrateInfoList.Add(info);
        }

        await ctx.SendAsync(PacketType.WorldClientGetDominionSabukTaxrateInfo, response);
    }
}
