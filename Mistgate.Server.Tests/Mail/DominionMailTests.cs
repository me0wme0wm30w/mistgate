using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Accounts;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Dominions;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Mail;
using Mistgate.Game.Costs;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Mail;

/// <summary>
/// Dominion mail ("Proclamation"): SYSTEM_DATA Mail_Send_King_* (2001) / Mail_Send_Emperor_* (1001) give the cool time
/// (MAIL_DOMINION_COOL_TIME), the cost and the lifetime of the sent mails.
/// </summary>
public sealed class DominionMailTests : IAsyncLifetime
{
    private const int Bicheon = 2001;

    private TestServer _server = null!;

    private long _master;

    private long _member;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _master = await _server.CreateCharacterAsync();
        _member = await CreateMemberOnSecondAccountAsync();
        _client = _server.Connect(_master);

        await _server.WithDbAsync(db =>
        {
            var guild = new Guild { Name = "G", MasterId = _master };
            db.Set<Guild>().Add(guild);
            db.SaveChanges();

            db.Set<GuildMember>().AddRange(
                new GuildMember { CharacterId = _master, GuildId = guild.Id, Grade = GuildService.GradeMaster },
                new GuildMember { CharacterId = _member, GuildId = guild.Id });
            db.Set<Dominion>().Add(new Dominion { Id = Bicheon, OwnerGuildId = guild.Id });

            return db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    /// <summary>A second account (CreateCharacterAsync shares the empty PlayerKey).</summary>
    private Task<long> CreateMemberOnSecondAccountAsync()
    {
        return _server.WithDbAsync(async db =>
        {
            var account = new Account { Login = "member", PlayerKey = "member" };
            var member = new Character { Account = account, Name = "Member", ClassId = 1 };

            db.Characters.Add(member);
            await db.SaveChangesAsync();

            return member.Id;
        });
    }

    private Task GiveGoldAsync(long amount)
    {
        return _server.WithDbAsync(db =>
        {
            var gold = new CharacterCurrency { CharacterId = _master, CostSubType = MoneyId.Gold, Amount = amount };
            db.Set<CharacterCurrency>().Add(gold);

            return db.SaveChangesAsync();
        });
    }

    private async Task<DominionMailOutcome> SendAsync()
    {
        DominionMailOutcome? outcome = null;
        var mail = new _send_mail_data { Title = "Hear ye" };

        await _client.RunAsync<DominionMailService>(async (service, _) =>
        {
            outcome = await service.SendAsync(_master, Bicheon, mail);
        });

        return outcome!;
    }

    private Task<int> MailsToMemberAsync()
    {
        return _server.WithDbAsync(db => db.Set<MailMessage>().CountAsync(mail => mail.ReceiverId == _member));
    }

    [GameDataFact]
    public void Rules_come_from_system_data()
    {
        var kingRule = DominionMailRule.For(TestServer.Data, 2001);
        var emperorRule = DominionMailRule.For(TestServer.Data, 1001);

        Assert.Equal(new DominionMailRule(15, 4, 400, 259200), kingRule);
        Assert.Equal(new DominionMailRule(15, 4, 1500, 259200), emperorRule);
    }

    [GameDataFact]
    public async Task A_proclamation_costs_its_gold_lives_three_days_and_a_second_one_hits_the_cool_time()
    {
        await GiveGoldAsync(1000);

        var first = await SendAsync();

        Assert.Equal(0, first.Result);
        Assert.Equal(600, first.Balance!.CurrentValue);
        var mail = await _server.WithDbAsync(db => db.Set<MailMessage>()
            .AsNoTracking()
            .SingleAsync(sent => sent.ReceiverId == _member));
        Assert.InRange((mail.ExpiresAt - DateTime.UtcNow).TotalSeconds, 259200 - 60, 259200);

        var second = await SendAsync();

        Assert.Equal((int)PacketError.MailDominionCoolTime, second.Result);
        Assert.Equal(first.LastSendTime, second.LastSendTime);
        Assert.Equal(1, await MailsToMemberAsync());
    }

    [GameDataFact]
    public async Task Not_enough_gold_sends_nothing()
    {
        await GiveGoldAsync(399);

        var outcome = await SendAsync();

        Assert.Equal((int)PacketError.MailSendCostNotEnough, outcome.Result);
        Assert.Equal(0, await MailsToMemberAsync());
    }
}
