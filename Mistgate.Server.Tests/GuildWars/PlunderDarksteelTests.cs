using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Dominions;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Costs;
using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Plunder;
using Mistgate.Game.World;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>
/// Plunder settlement (PlunderWarService.SettleAsync): a winning attacker takes the defender's dominion darksteel up to
/// GUILD_WAR_PLUNDER_REWARD.TaxMoneyMaxCnt into its guild funds; a held defense moves nothing; a replayed battle pays once.
/// </summary>
public sealed class PlunderDarksteelTests : IAsyncLifetime
{
    private const int PlunderId = 3010;

    private TestServer _server = null!;

    private TestClient _client = null!;

    private int _dominionId;

    private long _defender;

    private long _attacker;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());

        var plunder = TestServer.Data.Table("GUILD_WAR_PLUNDER").Find("PlunderId", PlunderId);
        _dominionId = plunder?.Int("Defender_DominionId") ?? 0;
        _defender = await AddGuildAsync("Defender");
        _attacker = await AddGuildAsync("Attacker");

        if (plunder is null)
        {
            return;
        }

        await _server.WithDbAsync(db =>
        {
            db.Set<Dominion>().Add(new Dominion { Id = _dominionId, OwnerGuildId = _defender });

            return db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    /// <summary>TaxMoneyMaxCnt of the plunder's reward row (null when the tables are not populated).</summary>
    private static long? TaxCap()
    {
        var data = TestServer.Data;
        var plunder = data.Table("GUILD_WAR_PLUNDER").Find("PlunderId", PlunderId);
        var reward = plunder is null
            ? null
            : data.Table("GUILD_WAR_PLUNDER_REWARD").Find("Plunder_Rewardid", plunder.Int("PlunderRewardid"));

        return reward?.Long("TaxMoneyMaxCnt");
    }

    private async Task<long> AddGuildAsync(string name)
    {
        var master = await _server.CreateCharacterAsync();

        return await _server.WithDbAsync(async db =>
        {
            var guild = new Guild { Name = name, MasterId = master };
            db.Set<Guild>().Add(guild);
            await db.SaveChangesAsync();

            return guild.Id;
        });
    }

    private Task StoreDarksteelAsync(long amount)
    {
        return _server.WithDbAsync(db =>
        {
            var storage = new DominionCurrency { DominionId = _dominionId, CostType = MoneyId.Darksteel, Amount = amount };
            db.Set<DominionCurrency>().Add(storage);

            return db.SaveChangesAsync();
        });
    }

    private GuildWarBattle Battle(long winner)
    {
        var battle = new GuildWarBattle
        {
            Id = 1,
            Kind = GuildWarKind.Plunder,
            SiteId = PlunderId,
            Round = 1,
            StageId = PlunderId,
            Zone = new Zone(88_001, PlunderId),
            Cycle = 1_700_000_000,
            WinnerGuildId = winner,
        };
        battle.Guilds[_defender] = GuildWarRules.CampDefense;
        battle.Guilds[_attacker] = GuildWarRules.CampOffense;

        return battle;
    }

    private Task SettleAsync(GuildWarBattle battle)
    {
        return _client.RunAsync<PlunderWarService>((plunder, _) => plunder.SettleAsync(battle));
    }

    private Task<long> StorageAsync()
    {
        return _server.WithDbAsync(db => db.Set<DominionCurrency>()
            .Where(currency => currency.DominionId == _dominionId && currency.CostType == MoneyId.Darksteel)
            .Select(currency => currency.Amount)
            .SingleAsync());
    }

    private Task<long> GuildDarksteelAsync(long guildId)
    {
        return _server.WithDbAsync(db => db.Set<GuildCurrency>()
            .Where(currency => currency.GuildId == guildId && currency.CostType == MoneyId.Darksteel)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    [GameDataFact]
    public async Task A_winning_attacker_takes_all_the_darksteel_below_the_cap()
    {
        if (TaxCap() is not > 1000) return;

        await StoreDarksteelAsync(1000);
        var battle = Battle(winner: _attacker);

        await SettleAsync(battle);

        Assert.Equal(0, await StorageAsync());
        Assert.Equal(1000, await GuildDarksteelAsync(_attacker));
        Assert.Equal(1000, PlunderWarService.PlunderedOf(battle));
    }

    [GameDataFact]
    public async Task A_winning_attacker_takes_no_more_than_the_cap()
    {
        if (TaxCap() is not { } cap) return;

        await StoreDarksteelAsync(cap + 500);

        await SettleAsync(Battle(winner: _attacker));

        Assert.Equal(500, await StorageAsync());
        Assert.Equal(cap, await GuildDarksteelAsync(_attacker));
    }

    [GameDataFact]
    public async Task A_held_defense_moves_no_darksteel_and_the_defender_wins()
    {
        if (TaxCap() is null) return;

        await StoreDarksteelAsync(1000);
        var battle = Battle(winner: 0);

        await SettleAsync(battle);

        Assert.Equal(_defender, battle.WinnerGuildId);
        Assert.Equal(1000, await StorageAsync());
        Assert.Equal(0, await GuildDarksteelAsync(_attacker));
        Assert.Equal(0, PlunderWarService.PlunderedOf(battle));
    }

    [GameDataFact]
    public async Task A_replayed_settlement_takes_the_darksteel_only_once()
    {
        if (TaxCap() is not { } cap) return;

        await StoreDarksteelAsync(cap + 1000);
        await SettleAsync(Battle(winner: _attacker));

        await SettleAsync(Battle(winner: _attacker));

        Assert.Equal(1000, await StorageAsync());
        Assert.Equal(cap, await GuildDarksteelAsync(_attacker));
    }
}
