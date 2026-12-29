using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Dominions;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.GuildWars;
using Mistgate.Game.Costs;
using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>
/// Siege settlement (SiegeWarService.SettleAsync) and what follows it: the castle's dominion changes hands with its rule
/// reset and appointments lapsed (storage stays), the result is stored with every fighter's score, the mail result screen
/// and the stakes come from the stored result once the battlefield is gone.
/// </summary>
public sealed class SiegeResultTests : IAsyncLifetime
{
    private const int SiegeId = 10101;
    private const long AttackerBid = 250_000;

    private TestServer _server = null!;

    private TestClient _client = null!;

    private int _dominionId;

    private long _defender;

    private long _attacker;

    private long _fighter;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());
        _fighter = await _server.CreateCharacterAsync();

        var siege = TestServer.Data.Table("GUILD_WAR_SIEGE").Find("SiegeId", SiegeId);
        _dominionId = siege?.Int("Reward_DominionId") is > 0 and var dominionId ? dominionId : SiegeId;
        _defender = await AddGuildAsync("Defender");
        _attacker = await AddGuildAsync("Attacker");

        await _server.WithDbAsync(db =>
        {
            db.Set<Dominion>().Add(new Dominion
            {
                Id = _dominionId,
                OwnerGuildId = _defender,
                OccupiedAt = DateTime.UtcNow.AddDays(-30),
                ImperialOrder = 7,
                Proclamation = "ours",
                TaxRate = 5,
                TaxRateNew = 9,
            });
            db.Set<DominionAppointment>().Add(new DominionAppointment
            {
                DominionId = _dominionId,
                Kind = DominionAppointmentKind.Title,
                Tid = 1,
                TargetId = _fighter,
            });
            db.Set<DominionCurrency>().Add(new DominionCurrency
            {
                DominionId = _dominionId,
                CostType = MoneyId.Darksteel,
                Amount = 4_000,
            });
            db.Set<SiegeBid>().Add(new SiegeBid { SiegeTid = SiegeId, GuildId = _attacker, Value = AttackerBid });

            return db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static bool HasSiege => TestServer.Data.Table("GUILD_WAR_SIEGE").Find("SiegeId", SiegeId) is not null;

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

    private GuildWarBattle Battle(long winner)
    {
        var battle = new GuildWarBattle
        {
            Id = 1,
            Kind = GuildWarKind.Siege,
            SiteId = SiegeId,
            Round = 1,
            StageId = 101,
            Zone = new Zone(88_101, 101),
            Cycle = 1_700_000_000,
            WinnerGuildId = winner,
        };
        battle.Guilds[_defender] = GuildWarRules.CampDefense;
        battle.Guilds[_attacker] = GuildWarRules.CampOffense;

        battle.User(_fighter, "Striker", _attacker).Add(2, 100, 1, 1_700_000_100);
        battle.User(_client.CharacterId, "Keeper", _defender).Add(1, 0, 0, 1_700_000_050);

        return battle;
    }

    private Task SettleAsync(GuildWarBattle battle)
    {
        return _client.RunAsync<SiegeWarService>((siege, _) => siege.SettleAsync(battle));
    }

    private Task<Dominion> DominionAsync()
    {
        return _server.WithDbAsync(db => db.Set<Dominion>().SingleAsync(dominion => dominion.Id == _dominionId));
    }

    private async Task<WORLD_CLIENT_ACK_SIEGE_MAIL_RANK_INFO> MailRankAsync()
    {
        WORLD_CLIENT_ACK_SIEGE_MAIL_RANK_INFO reply = null!;
        await _client.RunAsync<SiegeMailRankService>(async (mailRank, _) => reply = await mailRank.InfoAsync(SiegeId));

        return reply;
    }

    [GameDataFact]
    public async Task A_won_siege_hands_the_castle_over_and_ends_the_old_rule()
    {
        if (!HasSiege) return;

        await SettleAsync(Battle(winner: _attacker));

        var dominion = await DominionAsync();
        Assert.Equal(_attacker, dominion.OwnerGuildId);
        Assert.True(dominion.OccupiedAt > DateTime.UtcNow.AddMinutes(-1));
        Assert.Equal(0, dominion.ImperialOrder);
        Assert.Equal("", dominion.Proclamation);
        Assert.Equal(dominion.TaxRate, dominion.TaxRateNew);

        var titles = await _server.WithDbAsync(db => db.Set<DominionAppointment>().CountAsync());
        Assert.Equal(0, titles);

        var storage = await _server.WithDbAsync(db => db.Set<DominionCurrency>()
            .SingleAsync(currency => currency.DominionId == _dominionId && currency.CostType == MoneyId.Darksteel));
        Assert.Equal(4_000, storage.Amount);
    }

    [GameDataFact]
    public async Task A_held_castle_keeps_its_owner_and_occupation_time()
    {
        if (!HasSiege) return;

        var before = await DominionAsync();

        await SettleAsync(Battle(winner: 0));

        var after = await DominionAsync();
        Assert.Equal(_defender, after.OwnerGuildId);
        Assert.Equal(before.OccupiedAt, after.OccupiedAt);
        Assert.Equal(7, after.ImperialOrder);
    }

    [GameDataFact]
    public async Task The_result_is_stored_with_the_winning_camp_the_stake_and_every_fighter()
    {
        if (!HasSiege) return;

        await SettleAsync(Battle(winner: _attacker));

        var result = await _server.WithDbAsync(db => db.Set<GuildWarResult>()
            .Include(stored => stored.Fighters)
            .SingleAsync(stored => stored.Kind == (int)GuildWarKind.Siege));

        Assert.Equal(_attacker, result.WinnerGuildId);
        Assert.Equal(_defender, result.LoserGuildId);
        Assert.Equal(GuildWarRules.CampOffense, result.WinnerCamp);
        Assert.Equal(AttackerBid, result.OffenseBid);
        Assert.Equal(2, result.Fighters.Count);
        Assert.Contains(result.Fighters, fighter => fighter.Name == "Striker" && fighter.Occupation == 100);
    }

    [GameDataFact]
    public async Task The_mail_result_screen_comes_from_the_stored_result_once_the_battlefield_is_gone()
    {
        if (!HasSiege) return;

        await SettleAsync(Battle(winner: _attacker));

        var reply = await MailRankAsync();

        Assert.Equal(0u, reply.Result);
        Assert.Equal(GuildWarRules.CampOffense, reply.WinType);
        Assert.Equal((ulong)_attacker, reply.OffenseGuildSimpleInfo.GuildUid);
        Assert.Equal((ulong)_defender, reply.DefenseGuildSimpleInfo.GuildUid);
        Assert.Equal(["Striker", "Keeper"], reply.RankInfoList.Select(rank => rank.UserName));
        Assert.Equal([1u, 2u], reply.RankInfoList.Select(rank => rank.Ranking));
        Assert.Equal("Striker", reply.MvpUserName);
    }

    [GameDataFact]
    public async Task Before_any_siege_the_mail_result_screen_shows_only_the_defender()
    {
        if (!HasSiege) return;

        var reply = await MailRankAsync();

        Assert.Equal((ulong)_defender, reply.DefenseGuildSimpleInfo.GuildUid);
        Assert.Equal(0ul, reply.OffenseGuildSimpleInfo.GuildUid);
        Assert.Empty(reply.RankInfoList);
    }

    [GameDataFact]
    public async Task The_new_holder_shows_the_stake_it_paid_for_the_castle()
    {
        if (!HasSiege) return;

        await SettleAsync(Battle(winner: _attacker));

        _siege_info_in_normal normal = null!;
        await _client.RunAsync<SiegeInfoService>(async (siege, _) => normal = await siege.NormalInfoAsync(SiegeId));

        Assert.Equal(AttackerBid, normal.DefensePastBiddingValue);
    }
}
