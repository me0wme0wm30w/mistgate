using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>
/// The balances of a guild's funds on the scoped DbContext, unsaved changes included: a balance created or changed earlier
/// in the same request is the one read and changed again.
/// </summary>
internal sealed class GuildFunds(GameDbContext db)
{
    private DbSet<GuildCurrency> Set => db.Set<GuildCurrency>();

    public async Task<GuildCurrency> CurrencyAsync(long guildId, int costType)
    {
        var currency = Set.Local.FirstOrDefault(x => x.GuildId == guildId && x.CostType == costType)
            ?? await Set.FirstOrDefaultAsync(x => x.GuildId == guildId && x.CostType == costType);

        if (currency is null)
        {
            currency = new GuildCurrency { GuildId = guildId, CostType = costType };
            Set.Add(currency);
        }

        return currency;
    }

    /// <summary>Add (negative = spend) to a balance. Null when it would go negative.</summary>
    public async Task<_cost_info?> AddAsync(long guildId, int costType, long amount)
    {
        var currency = await CurrencyAsync(guildId, costType);
        if (currency.Amount + amount < 0)
        {
            return null;
        }

        currency.Amount += amount;

        return new _cost_info { CostSubType = costType, CurrentValue = currency.Amount };
    }

    public async Task<List<_cost_info>> ListAsync(long guildId)
    {
        var saved = await Set.Where(currency => currency.GuildId == guildId).ToListAsync();
        var unsaved = Set.Local.Where(currency => currency.GuildId == guildId && db.Entry(currency).State == EntityState.Added);

        return saved
            .Concat(unsaved)
            .DistinctBy(currency => currency.CostType)
            .Select(currency => new _cost_info { CostSubType = currency.CostType, CurrentValue = currency.Amount })
            .ToList();
    }
}
