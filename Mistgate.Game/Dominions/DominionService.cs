using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Dominions;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Costs;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Dominions;

/// <summary>
/// Dominions (GUILD_DOMINION) and guild-war sites (siege, strong point, sanctum, altar, plunder, sabuk): persisted owner,
/// tax, storage, titles and orders. War site statuses and schedules come from the war calendar
/// (GuildWars.GuildWarRegistry); owners change when a war is won or a site occupied, through
/// <see cref="DominionOwnershipService"/>.
/// </summary>
public sealed class DominionService(GuildService guilds)
{
    /// <summary>Tax money types: the request's "gold" is copper, "coin" is darksteel.</summary>
    public const int GoldCostType = MoneyId.Copper;
    public const int CoinCostType = MoneyId.Darksteel;
    public const long StorageMax = 1_000_000_000;
    public const int MaxTaxRate = 30;

    private static readonly int[] TaxCostTypes = [GoldCostType, CoinCostType];

    public GuildService Guilds => guilds;

    private GameTables Data => guilds.Data;

    private DbSet<Dominion> Set => guilds.Db.Set<Dominion>();

    private DbSet<DominionAppointment> Appointments => guilds.Db.Set<DominionAppointment>();

    private DbSet<DominionCurrency> Currencies => guilds.Db.Set<DominionCurrency>();

    public IReadOnlyList<CsvRow> Rows => Data.Table("GUILD_DOMINION").Rows;

    public CsvRow? Row(int dominionId) => Data.Table("GUILD_DOMINION").Find("DominionId", dominionId);

    public Task<Dominion?> FindAsync(int id) => Set.FirstOrDefaultAsync(dominion => dominion.Id == id);

    /// <summary>Persistent state for a dominion / war site, created with the table's default tax rates.</summary>
    public async Task<Dominion> GetAsync(int id)
    {
        var existing = await FindAsync(id);
        if (existing is not null)
        {
            return existing;
        }

        var row = Row(id);
        var dominion = new Dominion
        {
            Id = id,
            TaxRate = row?.Int("DominionDefaultTaxRate") ?? 0,
            TaxRateGold = row?.Int("DominionGoldTaxRate") ?? 0,
        };
        dominion.TaxRateNew = dominion.TaxRate;
        dominion.TaxRateNewGold = dominion.TaxRateGold;

        Set.Add(dominion);

        return dominion;
    }

    public Task<List<Dominion>> OwnedByAsync(long guildId)
    {
        if (guildId == 0)
        {
            return Task.FromResult(new List<Dominion>());
        }

        return Set.Where(dominion => dominion.OwnerGuildId == guildId).ToListAsync();
    }

    public async Task<Guild?> OwnerAsync(Dominion dominion) =>
        dominion.OwnerGuildId == 0 ? null : await guilds.FindAsync(dominion.OwnerGuildId);

    /// <summary>The caller as master of the guild owning the dominion, or the error to report.</summary>
    public async Task<(Dominion Dominion, Guild Guild, GuildMember Member, PacketError Error)> AsOwnerMasterAsync(
        long? characterId,
        int dominionId,
        PacketError notOwner,
        PacketError noAuthority)
    {
        var dominion = await GetAsync(dominionId);

        if (await guilds.MineAsync(characterId) is not (var guild, var member))
        {
            return (dominion, null!, null!, PacketError.GuildNotMember);
        }

        if (dominion.OwnerGuildId != guild.Id)
        {
            return (dominion, guild, member, notOwner);
        }

        if (member.Grade != GuildService.GradeMaster)
        {
            return (dominion, guild, member, noAuthority);
        }

        return (dominion, guild, member, PacketError.None);
    }

    // ---------------------------------------------------------------- storage / tax balances

    public async Task<DominionCurrency> CurrencyAsync(int dominionId, int costType)
    {
        var currency = await Currencies.FirstOrDefaultAsync(c => c.DominionId == dominionId && c.CostType == costType);
        if (currency is null)
        {
            currency = new DominionCurrency { DominionId = dominionId, CostType = costType };
            Currencies.Add(currency);
        }

        return currency;
    }

    public async Task<_cost_info?> AddCurrencyAsync(int dominionId, int costType, long amount)
    {
        var currency = await CurrencyAsync(dominionId, costType);
        var newAmount = currency.Amount + amount;

        if (newAmount < 0 || newAmount > StorageMax)
        {
            return null;
        }

        currency.Amount = newAmount;

        return new _cost_info { CostSubType = costType, CurrentValue = currency.Amount };
    }

    public async Task<List<DominionCurrency>> CurrenciesAsync(int dominionId) =>
        await Currencies.Where(currency => currency.DominionId == dominionId).ToListAsync();

    public async Task<List<_dominion_tax_info>> TaxInfosAsync(int dominionId)
    {
        var taxes = new List<_dominion_tax_info>();

        foreach (var costType in TaxCostTypes)
        {
            var currency = await CurrencyAsync(dominionId, costType);
            taxes.Add(new _dominion_tax_info { MoneyType = costType, TaxValue = (ulong)currency.Amount });
        }

        return taxes;
    }

    // ---------------------------------------------------------------- history

    public DominionHistory History(int dominionId, long guildId, int type, Action<DominionHistory>? fill = null)
    {
        var entry = new DominionHistory { DominionId = dominionId, GuildId = guildId, HistoryType = type };
        fill?.Invoke(entry);

        guilds.Db.Set<DominionHistory>().Add(entry);

        return entry;
    }

    // ---------------------------------------------------------------- appointments (titles, officials, prizes, sabuk)

    public Task<List<DominionAppointment>> AppointmentsAsync(int dominionId, DominionAppointmentKind kind) =>
        Appointments.Where(appointment => appointment.DominionId == dominionId && appointment.Kind == kind).ToListAsync();

    public Task<List<DominionAppointment>> AppointmentsAsync(DominionAppointmentKind kind) =>
        Appointments.Where(appointment => appointment.Kind == kind).ToListAsync();

    public DominionAppointment Appoint(
        int dominionId,
        DominionAppointmentKind kind,
        int tid,
        long targetId,
        string targetName,
        int worldId = 0,
        int value = 0,
        DateTime? endAt = null)
    {
        var appointment = new DominionAppointment
        {
            DominionId = dominionId,
            Kind = kind,
            Tid = tid,
            TargetId = targetId,
            TargetName = targetName,
            WorldId = worldId,
            Value = value,
            EndAt = endAt,
        };
        Appointments.Add(appointment);

        return appointment;
    }

    public void Remove(DominionAppointment appointment) => Appointments.Remove(appointment);

    public async Task<List<_dominion_prize_info>> PrizeInfosAsync(int dominionId)
    {
        var given = await AppointmentsAsync(dominionId, DominionAppointmentKind.Prize);
        var prizeGrades = Data.Table("GUILD_DOMINION_PRIZE").Rows.GroupBy(row => row.Int("DominionPrizeGrade"));

        return prizeGrades.Select(grade => PrizeInfo(grade, given)).ToList();
    }

    private static _dominion_prize_info PrizeInfo(IGrouping<int, CsvRow> grade, List<DominionAppointment> given)
    {
        var prizeIds = grade.Select(row => row.Int("DominionPrizeId")).ToHashSet();
        var awarded = given.Where(appointment => prizeIds.Contains(appointment.Tid)).ToList();

        var info = new _dominion_prize_info
        {
            PrizeGrade = grade.Key,
            PrizeCount = awarded.Count,
            PrizeMax = grade.Sum(row => row.Int("DominionPrizeLimit")),
        };
        info.PrizeCharacterList.AddRange(awarded.Select(appointment => (ulong)appointment.TargetId));

        return info;
    }

    // ---------------------------------------------------------------- views

    public async Task<_dominion_info> InfoAsync(Dominion dominion)
    {
        var owner = await OwnerAsync(dominion);
        var row = Row(dominion.Id);

        var info = new _dominion_info
        {
            DominionId = dominion.Id,
            TaxRate = dominion.TaxRate,
            TaxRateNew = dominion.TaxRateNew,
            TaxRateUpdateDate = dominion.TaxRateUpdatedAt is { } updatedAt ? (ulong)UnixTime.Seconds(updatedAt) : 0,
            IsTaxOn = owner is not null && (row?.Int("DominionCastleTaxPayEnable") ?? 1) > 0,
            ImperialOrder = dominion.ImperialOrder,
            ImperialOrderEndTime = dominion.ImperialOrderEndAt is { } orderEnd ? (ulong)UnixTime.Seconds(orderEnd) : 0,
            GuildUid = (ulong)dominion.OwnerGuildId,
            DominionType = row?.Int("Type") ?? 0,
            TaxRateGold = dominion.TaxRateGold,
            TaxRateNewGold = dominion.TaxRateNewGold,
            GuildInfo = GuildService.Simple(owner),
            IsStorageOpen = owner is not null,
            WorldId = owner?.WorldId ?? 0,
            CaptureMapColorId = dominion.CaptureMapColorId,
        };

        info.DominionPrizeList.AddRange(await PrizeInfosAsync(dominion.Id));

        foreach (var currency in await CurrenciesAsync(dominion.Id))
        {
            info.StorageCostInfo.Add(CostInfo(currency.CostType, currency.Amount));
            info.StorageGuildGiveCostInfo.Add(CostInfo(currency.CostType, currency.GivenToGuilds));
        }

        var taxes = await TaxInfosAsync(dominion.Id);
        info.TaxCostList.AddRange(taxes.Select(tax => CostInfo(tax.MoneyType, (long)tax.TaxValue)));

        if (dominion.ImperialOrder != 0)
        {
            info.ImperialOrderCountList.Add(new _imperial_order_count
            {
                ImperialOrderId = dominion.ImperialOrder,
                ImperialOrderCount = dominion.ImperialOrderCount,
            });
        }

        return info;
    }

    private static _cost_info CostInfo(int costType, long value) =>
        new() { CostSubType = costType, CurrentValue = value };

    /// <summary>Guild simple info of the current owner of a war site (empty when unowned).</summary>
    public async Task<_guild_simple_info> OwnerSimpleAsync(int siteId)
    {
        if (await FindAsync(siteId) is not { OwnerGuildId: > 0 } site)
        {
            return new _guild_simple_info();
        }

        return GuildService.Simple(await OwnerAsync(site));
    }

    public async Task<ulong> OccupyTimeAsync(int siteId) =>
        await FindAsync(siteId) is { OccupiedAt: { } occupiedAt } ? (ulong)UnixTime.Seconds(occupiedAt) : 0;

    /// <summary>Notify a character (if online) of a title / grade change.</summary>
    public Task NotifyAsync(long characterId, PacketType id, Google.Protobuf.IMessage message) =>
        guilds.SendAsync(characterId, id, message);

    public Task<Character?> CharacterAsync(long id, string name) =>
        id != 0 ? guilds.CharacterAsync(id) : guilds.CharacterByNameAsync(name);
}
