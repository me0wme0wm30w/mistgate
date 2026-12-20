using Mistgate.Game;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Dominion;

/// <summary>
/// CLIENT_GAME_DOMINION_STORAGE_INFO (60628) -> GAME_CLIENT_DOMINION_STORAGE_INFO. Dominion storage balances, tax income,
/// NPC shop and dark altar state.
/// </summary>
[Packet(PacketType.ClientGameDominionStorageInfo)]
public sealed class DominionStorageInfoHandler(DominionService dominions)
    : PacketHandler<CLIENT_GAME_DOMINION_STORAGE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DOMINION_STORAGE_INFO req)
    {
        var reply = new GAME_CLIENT_DOMINION_STORAGE_INFO { DominionTid = req.DominionTid };

        var row = dominions.Row(req.DominionTid);
        if (row is null)
        {
            reply.Result = GuildService.ErrorCode(PacketError.DominionTaxWithdrawalFailNotExistDominion);

            await ctx.SendAsync(PacketType.GameClientDominionStorageInfo, reply);
            return;
        }

        var dominion = await dominions.GetAsync(req.DominionTid);
        await dominions.Guilds.SaveAsync();

        foreach (var currency in await dominions.CurrenciesAsync(dominion.Id))
        {
            reply.StorageCostInfo.Add(Cost(currency.CostType, currency.Amount));
            reply.StorageCostInfoMax.Add(Cost(currency.CostType, DominionService.StorageMax));
            reply.StorageGuildGiveCostInfo.Add(Cost(currency.CostType, currency.GivenToGuilds));
        }

        var taxes = await dominions.TaxInfosAsync(dominion.Id);
        reply.StorageTaxIncome.AddRange(taxes.Select(tax => new _cost_info
        {
            CostSubType = tax.MoneyType,
            CurrentValue = (long)tax.TaxValue,
        }));

        if (await dominions.OwnerAsync(dominion) is { } owner)
        {
            var shopOpen = owner.ShopState == GuildNpcShopService.StateOpen;

            reply.NpcShopState = owner.ShopState;
            reply.NpcShopRemainCloseTime = shopOpen ? Math.Max(0, owner.ShopEndTime - UnixTime.Now) : 0;
            reply.NpcShopIncomeGold = owner.ShopIncome;
            reply.NpcShopBlackIronRemainCount = owner.ShopSellRemain;
        }

        var altars = dominions.Guilds.Data.Table("DARKALTAR").Rows.Where(altar =>
            altar.Int("Castle_DominionId") == dominion.Id
            || altar.Int("Defender_DominionId") == dominion.Id);
        foreach (var altar in altars)
        {
            reply.DarkAltarStateList.Add(new _dark_altar_state { DarkAltarId = (uint)altar.Int("Altar_Id") });
        }

        await ctx.SendAsync(PacketType.GameClientDominionStorageInfo, reply);
    }

    private static _cost_info Cost(int costType, long value) => new() { CostSubType = costType, CurrentValue = value };
}
