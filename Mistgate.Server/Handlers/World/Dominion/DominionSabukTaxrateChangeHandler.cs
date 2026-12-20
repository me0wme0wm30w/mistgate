using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_SABUK_TAXRATE_CHANGE -> WORLD_CLIENT_DOMINION_SABUK_TAXRATE_CHANGE. Sabuk master sets
/// per-world tax rates.
/// </summary>
[Packet(PacketType.ClientWorldDominionSabukTaxrateChange)]
public sealed class DominionSabukTaxrateChangeHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_SABUK_TAXRATE_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_SABUK_TAXRATE_CHANGE req)
    {
        var response = new WORLD_CLIENT_DOMINION_SABUK_TAXRATE_CHANGE();

        var (dominion, guild, _, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            GuildWarRules.SabukDominionId,
            PacketError.DominionTaxRateChagneFailNotMatchGuild,
            PacketError.DominionTaxRateChagneFailNotAuthority);

        var rates = req.ChangeTaxrateInfoList
            .SelectMany(world => world.SabukTaxrateInfos
                .Select(rate => (World: (int)world.WorldId, rate.MoneyType, rate.TaxRate)))
            .ToList();

        if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
        }
        else if (rates.Any(rate => rate.TaxRate < 0 || rate.TaxRate > DominionService.MaxTaxRate))
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionTaxRateChagneFailOverRate);
        }
        else
        {
            var stored = await dominions.AppointmentsAsync(dominion.Id, DominionAppointmentKind.SabukTaxRate);
            foreach (var rate in rates)
            {
                var storedRate = stored
                    .FirstOrDefault(entry => entry.WorldId == rate.World && entry.Tid == rate.MoneyType)
                    ?? dominions.Appoint(
                        dominion.Id,
                        DominionAppointmentKind.SabukTaxRate,
                        rate.MoneyType,
                        guild.Id,
                        guild.Name,
                        rate.World);
                storedRate.Value = rate.TaxRate;
            }

            await dominions.Guilds.SaveAsync();

            foreach (var world in req.ChangeTaxrateInfoList)
            {
                var info = new _dominion_sabuk_taxrate_info
                {
                    WorldId = world.WorldId,
                    GuildInfo = GuildService.Simple(guild),
                };
                info.SabukTaxrateInfos.AddRange(world.SabukTaxrateInfos);
                response.ChangeTaxrateInfoList.Add(info);
            }
        }

        await ctx.SendAsync(PacketType.WorldClientDominionSabukTaxrateChange, response);
    }
}
