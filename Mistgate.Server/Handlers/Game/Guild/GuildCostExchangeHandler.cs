using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_COST_EXCHANGE (60581) -> GAME_CLIENT_GUILD_COST_EXCHANGE. Donate personal money into guild funds
/// (GUILD_MONEY_EXCHANGE: received = sent * 100 / ExchangeRate), earning guild exp and a personal contribution reward.
/// The reply holds only the result: the member's new balances follow as COST_INFO.
/// </summary>
[Packet(PacketType.ClientGameGuildCostExchange)]
public sealed class GuildCostExchangeHandler(GuildService guilds, InventoryService inventory)
    : PacketHandler<CLIENT_GAME_GUILD_COST_EXCHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_COST_EXCHANGE req)
    {
        var balances = new ItemChanges();
        var result = await Exchange(ctx, req, balances);

        await ctx.SendAsync(
            PacketType.GameClientGuildCostExchange,
            new GAME_CLIENT_GUILD_COST_EXCHANGE { Result = result });

        if (result == 0)
        {
            await ItemOpsService.PushAsync(ctx, balances);
        }
    }

    private async Task<int> Exchange(PacketContext ctx, CLIENT_GAME_GUILD_COST_EXCHANGE req, ItemChanges balances)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        var row = guilds.Data.Table("GUILD_MONEY_EXCHANGE").Rows.FirstOrDefault(exchange =>
            exchange.Int("MoneyId_Send") == req.SendCostType
            && exchange.Int("MoneyId_Receive") == req.ExchangeCostType);
        if (row is null)
        {
            return GuildService.ErrorCode(PacketError.GuildDonationInvalidResource);
        }

        if (req.CostValue <= 0 || req.CostValue < row.Long("DonationMoneyMinValue"))
        {
            return GuildService.ErrorCode(PacketError.GuildDonationNotEnoughCost);
        }

        var rate = Math.Max(1, row.Long("ExchangeRate"));
        var received = req.CostValue * 100 / rate;
        if (received <= 0)
        {
            return GuildService.ErrorCode(PacketError.GuildDonationNotEnoughCost);
        }

        var donatedToday = await DonatedTodayAsync(member.CharacterId, req.ExchangeCostType);
        var dailyLimit = row.Long("DonationMoneyLimit");
        if (dailyLimit > 0 && donatedToday + received > dailyLimit)
        {
            return GuildService.ErrorCode(PacketError.GuildDonationDailyLimit);
        }

        if (await inventory.AddCurrencyAsync(member.CharacterId, req.SendCostType, -req.CostValue) is not { } sent)
        {
            return GuildService.ErrorCode(PacketError.GuildDonationNotEnoughCost);
        }

        balances.AddCost(sent);

        if (await guilds.AddCurrencyAsync(guild.Id, req.ExchangeCostType, received) is null)
        {
            return GuildService.ErrorCode(PacketError.GuildDonationMaxCost);
        }

        balances.AddCost(await RecordDonationAsync(guild, member.CharacterId, req.ExchangeCostType, received, row));

        return 0;
    }

    /// <summary>Logs the donation and pays its personal reward; returns the reward currency's new balance, if any.</summary>
    private async Task<_cost_info?> RecordDonationAsync(
        Domain.Guilds.Guild guild,
        long characterId,
        int costType,
        long received,
        CsvRow row)
    {
        var rewardType = row.Int("DonationReward_MoneyId");
        _cost_info? rewardBalance = null;
        if (rewardType > 0)
        {
            var reward = received * row.Long("DonationReward_MoneyRate") / 1000;
            rewardBalance = await inventory.AddCurrencyAsync(characterId, rewardType, reward);
        }

        guilds.Db.Set<GuildDonationLog>().Add(new GuildDonationLog
        {
            GuildId = guild.Id,
            CharacterId = characterId,
            CostType = costType,
            Amount = received,
        });
        guilds.History(guild.Id, GuildService.HistoryCostExchange, characterId, "", received, costType, received);
        await guilds.AddExpAsync(guild, received * row.Long("DonationReward_GuildExpRate") / 100);
        await guilds.SaveAsync();

        return rewardBalance;
    }

    private async Task<long> DonatedTodayAsync(long characterId, int costType)
    {
        var today = DateTime.UtcNow.Date;

        var donated = await guilds.Db.Set<GuildDonationLog>()
            .Where(log => log.CharacterId == characterId && log.CostType == costType && log.CreatedAt >= today)
            .SumAsync(log => (long?)log.Amount);

        return donated ?? 0;
    }
}
