using Mistgate.Domain.Guilds;
using Mistgate.Game.Costs;
using Mistgate.Game.Dominions;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>
/// Guild NPC shop: a dominion-owning guild puts guild goods (GuildNpcShopSellMoneyId) on sale at the dominion NPC for
/// GuildNpcShopBuyMoneyId; income is kept until taken out into GuildNpcShopSaveMoneyId guild funds. Sales run for one day.
/// </summary>
public sealed class GuildNpcShopService(GuildService guilds, DominionService dominions)
{
    public const int StateNone = 0;
    public const int StateOpen = 1;
    public const int StateClosed = 2;
    public const int SaleSeconds = 86400;

    private const int DefaultSaveMoneyId = 91;

    public int SellCostType => guilds.Info("GuildNpcShopSellMoneyId", MoneyId.Darksteel);

    public int BuyCostType => guilds.Info("GuildNpcShopBuyMoneyId", MoneyId.Gold);

    public int SaveCostType => guilds.Info("GuildNpcShopSaveMoneyId", DefaultSaveMoneyId);

    /// <summary>Closes a sale whose time ran out.</summary>
    public void Expire(Guild guild)
    {
        var timedOut = guild.ShopEndTime > 0 && guild.ShopEndTime <= UnixTime.Now;
        if (guild.ShopState == StateOpen && timedOut)
        {
            guild.ShopState = StateClosed;
        }
    }

    public bool IsOpen(Guild guild)
    {
        Expire(guild);

        return guild.ShopState == StateOpen;
    }

    public async Task<int> FirstDominionAsync(long guildId)
    {
        var owned = await dominions.OwnedByAsync(guildId);

        return owned.Select(dominion => dominion.Id).FirstOrDefault();
    }

    public async Task NotifyAsync(Guild guild, bool reopen)
    {
        var notify = new GAME_CLIENT_GUILD_NPC_SHOP_NOTIFY_BROADCAST
        {
            DominionIndex = await FirstDominionAsync(guild.Id),
            GuildShopState = guild.ShopState,
            IsReopen = reopen,
        };

        await guilds.BroadcastAsync(guild.Id, PacketType.GameClientGuildNpcShopNotifyBroadcast, notify);
    }

    /// <summary>Returns unsold goods to the guild funds.</summary>
    public async Task ReturnUnsoldAsync(Guild guild)
    {
        if (guild.ShopSellRemain > 0)
        {
            var costType = guild.ShopSellCostType == 0 ? SellCostType : guild.ShopSellCostType;
            await guilds.AddCurrencyAsync(guild.Id, costType, guild.ShopSellRemain);
        }

        guild.ShopSellRemain = 0;
    }
}
