using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_TAX_WITHDRAWAL -> WORLD_CLIENT_DOMINION_TAX_WITHDRAWAL. Move collected tax (copper /
/// darksteel) into the owner guild's funds.
/// </summary>
[Packet(PacketType.ClientWorldDominionTaxWithdrawal)]
public sealed class DominionTaxWithdrawalHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_TAX_WITHDRAWAL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_TAX_WITHDRAWAL req)
    {
        var response = new WORLD_CLIENT_DOMINION_TAX_WITHDRAWAL
        {
            DominionTid = req.DominionTid,
            WithdrawalGold = req.WithdrawalGold,
            WithdrawalCoin = req.WithdrawalCoin,
        };

        var (dominion, guild, _, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            req.DominionTid,
            PacketError.DominionTaxWithdrawalFailNotMatchGuild,
            PacketError.DominionTaxWithdrawalFailNotAuthority);

        if (dominions.Row(req.DominionTid) is null)
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionTaxWithdrawalFailNotExistDominion);
        }
        else if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
        }
        else if (!await HasEnoughTaxAsync(dominion.Id, req.WithdrawalGold, req.WithdrawalCoin))
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionTaxWithdrawalFailNotEnoughTax);
        }
        else
        {
            await dominions.AddCurrencyAsync(dominion.Id, DominionService.GoldCostType, -req.WithdrawalGold);
            await dominions.AddCurrencyAsync(dominion.Id, DominionService.CoinCostType, -req.WithdrawalCoin);
            await dominions.Guilds.AddCurrencyAsync(guild.Id, DominionService.GoldCostType, req.WithdrawalGold);
            await dominions.Guilds.AddCurrencyAsync(guild.Id, DominionService.CoinCostType, req.WithdrawalCoin);
            await dominions.Guilds.SaveAsync();
        }

        response.DominionTaxInfoList.AddRange(await dominions.TaxInfosAsync(req.DominionTid));
        await ctx.SendAsync(PacketType.WorldClientDominionTaxWithdrawal, response);
    }

    private async Task<bool> HasEnoughTaxAsync(int dominionId, long gold, long coin)
    {
        if (gold < 0 || coin < 0)
        {
            return false;
        }

        var goldTax = await dominions.CurrencyAsync(dominionId, DominionService.GoldCostType);
        if (goldTax.Amount < gold)
        {
            return false;
        }

        var coinTax = await dominions.CurrencyAsync(dominionId, DominionService.CoinCostType);

        return coinTax.Amount >= coin;
    }
}
