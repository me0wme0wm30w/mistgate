using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_TAX_RATE_CHANGE -> WORLD_CLIENT_DOMINION_TAX_RATE_CHANGE. The owner master changes the tax
/// rate (money type = copper -> gold rate, otherwise the main rate); online members get
/// WORLD_CLIENT_DOMINION_TAX_RATE_CHANGE_NOTIFY.
/// </summary>
[Packet(PacketType.ClientWorldDominionTaxRateChange)]
public sealed class DominionTaxRateChangeHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_TAX_RATE_CHANGE>
{
    private const int HistoryTaxRate = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_TAX_RATE_CHANGE req)
    {
        var response = new WORLD_CLIENT_DOMINION_TAX_RATE_CHANGE
        {
            DominionTid = req.DominionTid,
            ChangeRate = req.ChangeRate,
            ChangeMoneyType = req.ChangeMoneyType,
        };
        var isGold = req.ChangeMoneyType == DominionService.GoldCostType;

        var (dominion, guild, me, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            req.DominionTid,
            PacketError.DominionTaxRateChagneFailNotMatchGuild,
            PacketError.DominionTaxRateChagneFailNotAuthority);

        if (dominions.Row(req.DominionTid) is null)
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionTaxRateChagneFailNotExistDominion);
        }
        else if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
        }
        else if (req.ChangeRate < 0 || req.ChangeRate > DominionService.MaxTaxRate)
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionTaxRateChagneFailOverRate);
        }
        else if ((isGold ? dominion.TaxRateGold : dominion.TaxRate) == req.ChangeRate)
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionTaxRateChagneFailSameRate);
        }
        else
        {
            await ChangeRateAsync(req.ChangeRate, isGold, dominion, guild, me.CharacterId);
        }

        await ctx.SendAsync(PacketType.WorldClientDominionTaxRateChange, response);
    }

    private async Task ChangeRateAsync(
        int newRate,
        bool isGold,
        Domain.Dominions.Dominion dominion,
        Domain.Guilds.Guild guild,
        long myCharacterId)
    {
        if (isGold)
        {
            dominion.TaxRateGold = newRate;
            dominion.TaxRateNewGold = newRate;
        }
        else
        {
            dominion.TaxRate = newRate;
            dominion.TaxRateNew = newRate;
        }

        dominion.TaxRateUpdatedAt = DateTime.UtcNow;

        dominions.History(dominion.Id, guild.Id, HistoryTaxRate, history =>
        {
            history.TaxRate = newRate;
            history.SenderId = myCharacterId;
            history.SenderName = guild.MasterName;
        });
        await dominions.Guilds.SaveAsync();

        var notify = new WORLD_CLIENT_DOMINION_TAX_RATE_CHANGE_NOTIFY
        {
            DominionInfo = await dominions.InfoAsync(dominion),
        };
        await dominions.Guilds.BroadcastAsync(guild.Id, PacketType.WorldClientDominionTaxRateChangeNotify, notify);
    }
}
